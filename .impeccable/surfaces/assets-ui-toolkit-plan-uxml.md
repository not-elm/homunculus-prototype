---
version: 1
slug: "assets-ui-toolkit-plan-uxml"
primary_target: "Assets/UI Toolkit/plan.uxml"
related_targets: []
---

# 計画の画面（plan）

- 範囲: キャラクターの頭と胴の左に出る面。今日の計画、今している行動、今日のログを見て、計画の作り直しを頼む。
- モード: Operate。主役はキャラクターで、UI は引く。
- 使う人と場面: 自宅の PC で、キャラクターが何をしているか、これから何をするかを、作業の合間に確かめる。後ろには、壁紙やほかのアプリが来る。
- 役目: 今日の予定を 1 日の長さで見る。今している行動を知る。起きたことをさかのぼる。計画を作り直させる。
- 制約: Unity の UI Toolkit で作る。フォントは同梱せず、OS のフォントで出す。見た目の方向は DESIGN.md の「いつもの形」のまま。振る舞いは openspec/changes/add-replanning-and-plan-view の仕様に従う。
- 了承されたスケッチ: openspec/changes/add-replanning-and-plan-view/reference/plan-sketch.html（2026-12-16 に利用者が了承）
- 残っている判断: 記録の種類が増えたときの絞り込みと、種類の名前の表示。その変更で、見た目のレビューを受ける。

## Direction contract

**THESIS:** 今日の計画を、予定の長さが縦の広さになる 1 本の並びで見せ、今の予定の中に今している行動を入れる。行動の一覧とログのために、画面もメニューの項目も増やさない。

**OWN-WORLD:** 会話の画面と同じ、黒に近い半透明の面（スケッチは rgba(28, 30, 34, 0.92)、USS は 0.98）に明るい文字（#f0f1f3）と引いた文字（#a8abb3）。今を示すのは、面より明るい地（rgb(58, 61, 67)）と「いま」の札。知らせと失敗は琥珀（#e8c47c）。青は使わない。角丸 14px の面、角丸 6px の行、端の丸い札とボタン。動きはない。

**STORY:** 利用者は、開いてすぐに今の予定と今の行動が分かり、押せば行動の並びが開き、「ログ」でここまでに起きたことを読み、気が変われば「作り直す」を押す。

**FIRST VIEWPORT:** 頭と胴の左に、幅 320px。上の端を頭にそろえる。上から、「計画」と「ログ」の札と閉じる印、予定の並び（360px まで）、幅いっぱいの「作り直す」。今の予定の行だけが明るい地で、右の端に山形の印がある。

**FORM:** 1 日の長さで見せる並び。3 つの案の先頭で、利用者が選んだ。seed:ed8faf6fb567106f

**FINISH:** "unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance"
