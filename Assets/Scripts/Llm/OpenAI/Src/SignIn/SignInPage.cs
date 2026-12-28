namespace Hmcs.Llm.OpenAI
{
    /// <summary>サインインのあとに、ブラウザーに出すページ。</summary>
    internal static class SignInPage
    {
        const string Style =
            "html{height:100%;background:#1c1e22;color:#f0f1f3;font-family:'Yu Gothic UI','Hiragino Sans',sans-serif}" +
            "body{height:100%;margin:0;display:flex;flex-direction:column;align-items:center;justify-content:center;gap:8px}" +
            "h1{margin:0;font-size:20px;font-weight:600}p{margin:0;font-size:15px;color:#a8abb3}";

        /// <summary>見出しを決めて、アプリに戻るよう促すページを作る。</summary>
        /// <param name="heading">見出し。決まった文だけを渡し、届いた値は入れない。</param>
        internal static string Create(string heading)
        {
            return "<!DOCTYPE html><html lang=\"ja\"><head><meta charset=\"utf-8\"><title>Homunculus</title>" +
                $"<style>{Style}</style></head><body><h1>{heading}</h1>" +
                "<p>この画面を閉じて、アプリに戻ってください。</p></body></html>";
        }
    }
}
