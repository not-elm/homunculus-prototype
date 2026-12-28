using System;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Actions;
using Hmcs.Actions.Host;
using Hmcs.Conversation;
using Hmcs.Living;
using Hmcs.Llm;
using Hmcs.Llm.OpenAI;
using Hmcs.Llm.Ruri;
using Hmcs.Memory;
using Hmcs.Memory.Sqlite;
using Hmcs.Planning;
using Hmcs.Remembering;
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
        /// <remarks>データベースと AI の接続は、サインインしている間、開いておく。1 日が止まっても、会話はそのまま使える。</remarks>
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
                LogDayFailure(error);
                talkPartner.GiveUp(error);
            }
        }

        async UniTask LiveUntilStoppedAsync(CancellationToken cancellationToken)
        {
            var actions = RegisterBuiltInActions();
            await RestoreSignInAsync(cancellationToken);
            var mods = await LoadModsAsync(cancellationToken);
            try
            {
                RegisterModActions(mods, actions);
                await LiveWhileSignedInAsync(actions, cancellationToken);
            }
            finally
            {
                UnloadMods(mods);
            }
        }

        /// <summary>サインインしている間だけ、データベースと AI につないで 1 日を回すことを、取り消されるまでくり返す。</summary>
        /// <param name="actions">キャラクターが選べる行動。</param>
        /// <param name="cancellationToken">アプリの終わりの合図。</param>
        async UniTask LiveWhileSignedInAsync(ActionRegistry actions, CancellationToken cancellationToken)
        {
            var periods = new SignedInPeriods(() => IsSignedIn, period => LiveWithAiAsync(actions, period));
            periods.Ended += LeaveDay;
            periods.Failed += error =>
            {
                LogDayFailure(error);
                talkPartner.GiveUp(error);
            };
            await periods.RunAsync(cancellationToken);
        }

        /// <summary>サインインが終わったので、会話の相手と計画を取り下げ、計画の画面を閉じる。話しかけの吹き出しは消し、開いている会話の画面は、打ちかけの文を残すために、閉じない。</summary>
        void LeaveDay()
        {
            Debug.Log($"{LogPrefix} ChatGPT のサインインが終わったので、キャラクターの 1 日を止める。サインインしたら、続きから始める。");
            talkPartner.Withdraw();
            planKeeper.Clear();
            if (planPanel != null) planPanel.Close();
            if (talkView != null) talkView.CloseSpeech();
        }

        /// <summary>データベースと AI につなぎ、会話の相手を用意して、キャラクターの 1 日を、取り消されるまで回す。</summary>
        /// <param name="actions">キャラクターが選べる行動。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        async UniTask LiveWithAiAsync(ActionRegistry actions, CancellationToken cancellationToken)
        {
            talkPartner.Prepare();
            var databasePath = Path.Combine(Application.persistentDataPath, DatabaseFileName);
            var database = await MemoryDatabase.OpenAsync(databasePath, cancellationToken);
            try
            {
                using var connection = new OpenAIConnection(session);
                using var embeddings = new RuriEmbeddings();
                // NOTE: アプリを終えるときは、次のフレームが来ないので、using まで進まない。取り消されたら、その場で閉じる。
                using var closing = cancellationToken.Register(embeddings.Dispose);
                var model = connection.CreateLanguageModel(ModelName);
                var persona = await ProvisionalPersona.FindOrSaveAsync(database.Personas, cancellationToken);
                var parts = await StartRememberingAsync(database, embeddings, model, persona, cancellationToken);
                // NOTE: 起動の前の会話を閉じる区切りを、起動のあとの発言より先に保存先へ頼むため、会話の相手を用意する前に始める。
                var memorizer = StartMemorizingConversations(parts.Keeper, database, model, cancellationToken);
                talkPartner.Use(new Conversationalist(model, database.ChatHistory, () => DateTime.Now, parts.ReplyRecall), persona);
                parts.Reviser.Revised += (_, revised) =>
                {
                    if (!cancellationToken.IsCancellationRequested) talkPartner.UsePersona(revised);
                };
                talkPartner.JudgeWith(
                    new ReplyJudge(model, database.ChatHistory, () => DateTime.Now), planKeeper, memorizer, cancellationToken);
                await RunDayLoopUntilFailedAsync(database, model, actions, persona, parts, cancellationToken);
                await UniTask.WaitUntilCanceled(cancellationToken);
            }
            finally
            {
                await database.DisposeAsync();
            }
        }

        static void LogDayFailure(Exception error)
        {
            Debug.LogException(error);
            Debug.LogError($"{LogPrefix} キャラクターの 1 日が、失敗で止まった（{error.GetType().Name}）。");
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

        /// <summary>行動があれば、キャラクターの 1 日を回す。失敗で止まったら、ログに出して終わる。取り消されたら、その例外で終わる。</summary>
        /// <param name="database">計画の保存先を持つデータベース。</param>
        /// <param name="model">計画と予定を頼む AI。</param>
        /// <param name="actions">キャラクターが選べる行動。</param>
        /// <param name="persona">1 日を回すペルソナ。</param>
        /// <param name="parts">始めた行動を観察の記憶として足す部品と、反応のために記憶を選ぶ部品と、今日の計画を新しく作る前に目標を書き換える部品。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        async UniTask RunDayLoopUntilFailedAsync(
            MemoryDatabase database,
            ILanguageModel model,
            ActionRegistry actions,
            Persona persona,
            RememberingParts parts,
            CancellationToken cancellationToken)
        {
            if (actions.All.Count == 0)
            {
                Debug.LogWarning($"{LogPrefix} 行動が 1 つもつながれていないので、キャラクターの 1 日を回さない。");
                return;
            }

            try
            {
                await RunDayLoopAsync(database, model, actions, persona, parts, cancellationToken);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                LogDayFailure(error);
            }
        }

        /// <summary>キャラクターの体を待ってから、1 日を回す。体のない行動の実行は、起きない。</summary>
        /// <param name="database">計画の保存先を持つデータベース。</param>
        /// <param name="model">計画と予定を頼む AI。</param>
        /// <param name="actions">キャラクターが選べる行動。</param>
        /// <param name="persona">1 日を回すペルソナ。</param>
        /// <param name="parts">始めた行動を観察の記憶として足す部品、行動の間に考える部品、反応のために記憶を選ぶ部品、目標を書き換える部品。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        async UniTask RunDayLoopAsync(
            MemoryDatabase database,
            ILanguageModel model,
            ActionRegistry actions,
            Persona persona,
            RememberingParts parts,
            CancellationToken cancellationToken)
        {
            var body = await WaitForBodyAsync(cancellationToken);
            var planner = new DailyPlanner(model, database.DailyPlans);
            var recorder = new ActivityRecorder(database.ActivityLog, () => DateTime.Now);
            var loop = new DayLoop(
                planner,
                new PlanDecomposer(model),
                actions,
                new ActionRunner(() => DateTime.Now, body, recorder.RecordNote, new ActionMind(parts.Thinker)),
                () => DateTime.Now,
                parts.Reviser);
            recorder.Follow(parts.Reviser);
            LogEvents(loop);
            new ActionObserver(parts.Keeper, () => DateTime.Now).Follow(loop);
            loop.PlanReady += talkPartner.UsePlan;
            await KeepPlanAsync(planner, loop, recorder, database.ActivityLog, persona, cancellationToken);

            Debug.Log($"{LogPrefix} キャラクターの 1 日を回し始める。行動は {actions.All.Count} 個。");
            await RunWithReactionsAsync(
                () => loop.RunAsync(persona, cancellationToken),
                stop => StartReacting(parts, database.ChatHistory, model, recorder, stop),
                cancellationToken);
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
