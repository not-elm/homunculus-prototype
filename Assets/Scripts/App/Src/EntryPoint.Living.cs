using System;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Actions;
using Hmcs.Actions.Host;
using Hmcs.Living;
using Hmcs.Llm;
using Hmcs.Llm.OpenAI;
using Hmcs.Memory.Sqlite;
using Hmcs.Planning;
using UnityEngine;

namespace Hmcs.App
{
    public partial class EntryPoint
    {
        const string LogPrefix = "[App]";
        const string ModelName = "gpt-6.2-sol";
        const string DatabaseFileName = "memory.db";

        /// <summary>最初から入っている行動。シーンでつなぐ。</summary>
        [SerializeField] ActionDefinition[] builtInActions;

        /// <summary>キャラクターの 1 日を、取り消されるまで回す。止まった理由は、ログに出す。</summary>
        /// <param name="cancellationToken">取り消しの合図。</param>
        async UniTaskVoid LiveAsync(CancellationToken cancellationToken)
        {
            try
            {
                await LiveUntilStoppedAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                Debug.Log($"{LogPrefix} キャラクターの 1 日を止めた。");
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                Debug.LogError($"{LogPrefix} キャラクターの 1 日が、失敗で止まった（{error.GetType().Name}）。");
            }
        }

        async UniTask LiveUntilStoppedAsync(CancellationToken cancellationToken)
        {
            var apiKey = ApiKeySource.Find();
            var actions = RegisterBuiltInActions();
            if (!CanLive(apiKey, actions)) return;

            var databasePath = Path.Combine(Application.persistentDataPath, DatabaseFileName);
            var database = await MemoryDatabase.OpenAsync(databasePath, cancellationToken);
            try
            {
                using var connection = new OpenAIConnection(apiKey);
                var model = connection.CreateLanguageModel(ModelName);
                await RunDayLoopAsync(database, model, actions, cancellationToken);
            }
            finally
            {
                await database.DisposeAsync();
            }
        }

        ActionRegistry RegisterBuiltInActions()
        {
            var registry = new ActionRegistry();
            foreach (var action in builtInActions ?? Array.Empty<ActionDefinition>())
            {
                if (action != null) registry.Register(action);
            }

            return registry;
        }

        static bool CanLive(string apiKey, ActionRegistry actions)
        {
            if (apiKey == null)
            {
                Debug.LogWarning(
                    $"{LogPrefix} API キーが見つからないので、キャラクターの 1 日を回さない。環境変数 {ApiKeySource.VariableName} に入れる。");
                return false;
            }

            if (actions.All.Count > 0) return true;

            Debug.LogWarning($"{LogPrefix} 行動が 1 つもつながれていないので、キャラクターの 1 日を回さない。");
            return false;
        }

        static async UniTask RunDayLoopAsync(
            MemoryDatabase database, ILanguageModel model, ActionRegistry actions, CancellationToken cancellationToken)
        {
            var persona = await ProvisionalPersona.FindOrSaveAsync(database.Personas, cancellationToken);
            var loop = new DayLoop(
                new DailyPlanner(model, database.DailyPlans),
                new PlanDecomposer(model),
                actions,
                new ActionRunner(() => DateTime.Now),
                () => DateTime.Now);
            LogEvents(loop);

            Debug.Log($"{LogPrefix} キャラクターの 1 日を回し始める。行動は {actions.All.Count} 個。");
            await loop.RunAsync(persona, cancellationToken);
        }

        /// <summary>していることを、ログに出す。AI が書いた文（予定の文、行動ですることの文）は出さない。</summary>
        /// <param name="loop">していることを知らせる、1 日を回す部品。</param>
        static void LogEvents(DayLoop loop)
        {
            loop.PlanReady += plan =>
                Debug.Log($"{LogPrefix} 計画を用意した: {plan.Date:MM/dd}、予定は {plan.Entries.Count} 個。");
            loop.ScheduleReady += schedule =>
                Debug.Log($"{LogPrefix} 予定を分けた: {schedule.Start:HH:mm}-{schedule.End:HH:mm}、行動は {schedule.Steps.Count} 個。");
            loop.StepStarted += step =>
                Debug.Log($"{LogPrefix} 行動を始めた: {step.Action.Id} {step.Start:HH:mm}-{step.End:HH:mm}");
            loop.StepEnded += LogStepEnd;
            loop.RetryScheduled += (error, retryAt) =>
                Debug.LogWarning($"{LogPrefix} AI に頼めなかった（{error.Kind}）。{retryAt:HH:mm:ss} に頼み直す。");
        }

        static void LogStepEnd(ActionStep step, ActionResult result)
        {
            Debug.Log($"{LogPrefix} 行動が終わった: {step.Action.Id}（{result.Outcome}）");
            if (result.Error != null) Debug.LogException(result.Error);
        }
    }
}
