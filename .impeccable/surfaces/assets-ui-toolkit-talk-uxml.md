---
version: 1
slug: "assets-ui-toolkit-talk-uxml"
primary_target: "Assets/UI Toolkit/talk.uxml"
related_targets: []
---

# 会話の画面（talk）

- 範囲: キャラクターの横に出る、吹き出しと入力欄。製品全体の見た目の、最初の面である。
- モード: Experience。主役はキャラクターで、UI は引く。
- 使う人と場面: 自宅の PC で、作業や遊びの合間に話しかける。後ろには、壁紙やほかのアプリが来る。
- 役目: キャラクターの返事を読み、その場で打って返す。
- 制約: Unity の UI Toolkit で作る。フォントは同梱せず、OS のフォントで出す。過去のやり取りは並べない。振る舞いは openspec/changes/add-conversation-ui の仕様に従う。
- 仕上げの基準: Raycast、Spotlight、OS の通知のような、デスクトップに浮く小さな道具（仮置き。利用者の答えはまだない）。
- 選ばれたスケッチ: openspec/changes/add-conversation-ui/reference/talk-sketch.html

## Direction contract

**THESIS:** キャラクターの横に、いちばん新しい返事 1 つと入力欄 1 つだけを置く、静かな暗いパネル。発言が上から下へ並ぶ、チャットの画面にはしない。

**OWN-WORLD:** 黒に近い半透明の面（スケッチは rgba(28, 30, 34, 0.92)。USS では、色をリニアの空間で重ねるので 0.98）に、明るい文字（#f0f1f3）。色は青 1 色（#4c8dff）で、送るボタンとカーソルにだけ使う。角丸 14px の吹き出しと、高さ 40px で端の丸い入力欄。下へ落ちる柔らかい影。文字は OS の UI のフォント。

**STORY:** 利用者は、キャラクターが話したと分かり、その場で打って返し、Esc で元の作業に戻る。

**FIRST VIEWPORT:** 頭と胴の右に、幅 320px。入力欄の上の端を胴の高さの真ん中にそろえ、その 8px 上に吹き出しを置く。入力欄の右の端に、青い丸の送るボタン、その右に閉じる印。

**FORM:** いつもの形（この種のアプリの標準）。利用者が、見た目を選ぶページで、3 つの中から選んだ。seed:3ec3c28714d97c46

**FINISH:** "unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance"
