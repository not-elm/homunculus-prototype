---
name: Homunculus
description: キャラクターの横に浮く、静かな暗いパネル。
colors:
  surface: "rgba(28, 30, 34, 0.98)"
  text: "#f0f1f3"
  text-muted: "#a8abb3"
  text-pressed: "#ffffff"
  accent: "#4c8dff"
  accent-hover: "#68a0ff"
  accent-pressed: "#3a78e8"
  accent-disabled: "#2d456f"
  icon-disabled: "#6c6e71"
  notice: "#e8c47c"
typography:
  body:
    fontSize: "14px"
rounded:
  bubble: "14px"
  pill: "20px"
spacing:
  gap: "8px"
  inset-y: "12px"
  inset-x: "16px"
components:
  bubble:
    backgroundColor: "{colors.surface}"
    textColor: "{colors.text}"
    typography: "{typography.body}"
    rounded: "{rounded.bubble}"
    padding: "12px 16px"
    width: "320px"
  bubble-notice:
    textColor: "{colors.notice}"
  entry:
    backgroundColor: "{colors.surface}"
    textColor: "{colors.text}"
    typography: "{typography.body}"
    rounded: "{rounded.pill}"
    padding: "0 6px 0 16px"
    height: "40px"
    width: "320px"
  entry-placeholder:
    textColor: "{colors.text-muted}"
  button-send:
    backgroundColor: "{colors.accent}"
    textColor: "{colors.text-pressed}"
    rounded: "14px"
    size: "28px"
  button-send-hover:
    backgroundColor: "{colors.accent-hover}"
  button-send-active:
    backgroundColor: "{colors.accent-pressed}"
  button-send-disabled:
    backgroundColor: "{colors.accent-disabled}"
    textColor: "{colors.icon-disabled}"
  button-close:
    textColor: "{colors.text-muted}"
    width: "30px"
    height: "40px"
  button-close-hover:
    textColor: "{colors.text}"
  button-close-active:
    textColor: "{colors.text-pressed}"
  menu:
    backgroundColor: "rgba(28, 30, 34, 0.92)"
    rounded: "8px"
    padding: "4px"
  menu-item:
    textColor: "{colors.text}"
    typography: "{typography.body}"
    rounded: "4px"
    padding: "0 12px"
    height: "32px"
---

# Design System: Homunculus

## Overview

**Creative North Star: "いつもの形"**

この種のアプリでなじみのある形である。半透明の暗いパネル、角丸、明るい文字に、青の 1 色を使う。独自の世界観は持たせない。主役はキャラクターで、UI は引く。

後ろには、利用者の壁紙やほかのアプリが来る。明るい画面の上でも暗い画面の上でも読めるよう、面が自分の暗い地を持つ。

元にしたのは、出荷した会話の画面（`Assets/UI Toolkit/talk.uss`、`talk.uxml`）である。Unity 6000.7 の UI Toolkit で作る。USS は CSS の一部しか持たない。右クリックのメニュー（`menu.uss`）は古い形のままで、まだこの決まりに合わせていない。

**Key Characteristics:**

- 暗い面 1 色、明るい文字 1 色、青 1 色である。
- 動きも光もない。
- チャットのアプリに見せない。置くのは、いちばん新しい返事 1 つと入力欄 1 つだけである。

## Colors

黒に近い面に明るい灰の文字を置き、青を 2 か所にだけ使う。

### Primary

- **送る青**（`accent`）: 送るボタンの地と、入力欄のカーソルに使う。選んだ文字の地は、同じ青の 35% である。
- **明るい青**（`accent-hover`）と**押した青**（`accent-pressed`）: 送るボタンに重ねたときと、押したときの地である。
- **沈んだ青**（`accent-disabled`）: 送れない間の、送るボタンの地である。矢印は `icon-disabled` にする。

### Neutral

- **夜の面**（`surface`）: 吹き出しと入力欄の地である。
- **明るい文字**（`text`）: 返事と、打った文に使う。
- **引いた文字**（`text-muted`）: 何も打っていない間の文と、閉じる印に使う。
- **琥珀の知らせ**（`notice`）: 返事ではない知らせの文字に使う。

### Named Rules

**The Linear Blend Rule.** この製品は、色をリニアの空間で重ねる。半透明の暗い面は、ブラウザーより明るく出る。面の不透明度は、USS では 0.98 にする。スケッチの 0.92 と同じ見え方になる。

**The Written Colour Rule.** `opacity` で薄くしない。同じ理由で、思ったより明るく出る。薄くした結果の色を、そのまま書く。送れない間の送るボタンは、`opacity: 1` と `accent-disabled` を書いている。

**The One Blue Rule.** 青は、送るボタンとカーソルにだけ使う。ほかの所に青を足さない。

**The Notice Rule.** 知らせは、琥珀の文字で出す。色だけに頼らず、文も返事と読み違えない書き方にする（例: 「返事を受け取れませんでした。少し待ってから、もう一度送ってください。」）。

## Typography

**Body Font:** フォントは同梱しない。文字は、Unity の代わりのフォントの仕組みを通して、OS のフォントで出る。

### Hierarchy

- **Body**（14px、太さは既定）: 返事、知らせ、入力欄、メニューの項目。今ある文字の大きさは、これ 1 つである。

### Named Rules

**The No Line-Height Rule.** Unity 6000.7 の USS には `line-height` がない。行の間は、フォントの既定のままにする。行の間を前提にした高さを決めない。

## Layout

- 画面の縮尺は、`PanelSettings` で画面の大きさに合わせる。基準は 1200x800 である。値は、この基準での px である。
- 会話の画面は、幅 320px で、キャラクターの頭と胴の右に置く。吹き出しと入力欄の間は 8px である。
- 吹き出しの高さは 240px までで、超えたら中を縦に送る。送る印は幅 4px の細い棒で、矢印のボタンは出さない。
- メニューのパネルは並びの順が 100、会話は 0 である。メニューは会話の上に描かれる。
- 余白は 8px、12px、16px を使う。入力欄の右だけは 6px で、送るボタンの丸を端の丸みに沿わせる。

## Elevation & Depth

面は、下へ落ちる柔らかい影を 1 つだけ持つ。光る縁や、色の付いた影は使わない。

**Shadow Vocabulary**

- **浮く面**（`box-shadow: 0 8px 24px rgba(0, 0, 0, 0.35)`）: 吹き出しと入力欄に使う。

## Shapes

- 吹き出しは角丸 14px である。しっぽは付けない。
- 入力欄は高さ 40px、角丸 20px で、端が丸い。送るボタンは直径 28px の丸である。
- 縁の線は引かない。面と影だけで分ける。
- アイコンは、線だけの絵である（白、太さ 1.6〜1.8、端は丸い）。色は USS の `-unity-background-image-tint-color` で付ける。

## Components

### 吹き出し（`.talk-bubble`、`.talk-text`）

返事を 1 つだけ見せる面である。返事がない間は出さない。待つ間は、動かない「…」を出す。知らせのときは、文字を `notice` にする（`.talk-text--notice`）。

### 入力欄（`.talk-entry`、`.talk-input`）

端の丸い 1 行の面である。中の入力欄は、地も縁も消し、余白を 0 にする。何も打っていない間は「話しかける…」を `text-muted` で出す。カーソルは `accent` である。

### 送るボタン（`.talk-send`）

青い丸に、白い上向きの矢印（14px）を置く。重ねたときとフォーカスのときは `accent-hover`、押したときは `accent-pressed`、送れない間は `accent-disabled` である。名前は「送る」で、ツールチップで出す。

### 閉じるボタン（`.talk-close`）

地のない、斜めの十字（12px）である。当たる範囲は 30x40px である。色は `text-muted` で、重ねたときは `text`、押したときは白にする。地は、どの状態でも透明のままである。

### メニュー（`.menu`、`.menu-item`）: 古い形

色は同じだが、まだこの決まりに合っていない。角丸は 8px（項目は 4px）、面の不透明度は 0.92 で、影はない。項目は高さ 32px で、重ねたときは白の 6%、押したときは白の 10% を地にする。合わせるのは、別の変更である。新しい面の手本にしない。

## Do's and Don'ts

### Do:

- **Do** ボタンの `:hover`、`:focus`、`:active` の地を、実行時の既定のテーマに勝つ強さのセレクターで上書きする（例: `.talk-entry > .talk-close:hover:enabled`）。弱いと、既定の灰の地が出る。
- **Do** アイコンを SVG のアセットにし、取り込みで表示域を残す（`ViewportOptions = PreserveViewport`。`.meta` では `viewportOptions: 1`）。残さないと、Unity が線の外形で切り取り、アイコンが大きく出る。
- **Do** 矢印と十字を、絵のアセットで描く。
- **Do** 明るい背景と暗い背景の両方で、面と文字が読めるかを確かめる。

### Don't:

- **Don't** チャットのアプリに見せない。過去のやり取りの一覧、利用者の発言の吹き出し、アバターや名前の欄、吹き出しのしっぽを足さない。
- **Don't** 動きと光を足さない。待つ印は、動かない「…」である。
- **Don't** `opacity` で薄くしない。結果の色を書く。
- **Don't** `line-height` を書かない。この USS にはない。
- **Don't** フォントを同梱した前提で、字の幅や高さを決めない。
- **Don't** 文字の「×」や「↑」を、アイコンの代わりにしない。
- **Don't** 前作のホログラム風の UI と光の色を持ち込まない。
- **Don't** メニューの角丸 8px を、新しい面に写さない。
