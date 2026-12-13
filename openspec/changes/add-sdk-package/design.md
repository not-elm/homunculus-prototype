# Design

## Context

動機と範囲は `proposal.md`、満たすべきことは `specs/mod-sdk/spec.md` にある。ここでは、作り方に効く事実だけを書く。

- 拡張の方針は `PRODUCT.md` にある。作者は Unity を使う人で、SDK を自分のプロジェクトに入れ、エディターから拡張をビルドする。コードを含む拡張は、DLL としてアプリに読み込まれる。
- 拡張の DLL は、アセンブリの名前で、アプリの中の約束のアセンブリにつながる。作者のプロジェクトとアプリが、同じ名前のアセンブリを持つ必要がある。
- `Hmcs.Memory` と `Hmcs.Llm` は、どちらも `UniTask` だけを参照する。実装（SQLite、OpenAI）を知らず、テストに `internal` を見せてもいない。
- これらを使う asmdef（`Hmcs.Memory.Sqlite`、`Hmcs.Llm.OpenAI`、`Hmcs.Planning`、テスト）は、アセンブリの名前で参照している。
- `decouple-persona-storage` の設計は、`Packages/` に UPM パッケージとして分ける案を、「ほかのプロジェクトで使い回す予定がない」として採らなかった。この変更は、それを改める。

リポジトリの外の使い捨てのプロジェクト（隣のフォルダー `hmcs-mod-spike`）で、Unity 6000.7.0f1 を使い、次のことを確かめた。

| 確かめたこと | 結果 |
|---|---|
| `Memory/Src` と `Llm/Src` の写しに `package.json` を足してローカルのパッケージにし、UniTask だけを入れた新しいプロジェクトから参照する | コンパイルでき、`Hmcs.Memory.dll` と `Hmcs.Llm.dll` ができる。ペルソナの一覧を読み、AI に文章を頼むコードも通る |
| `package.json` に UniTask への依存を版の番号（`2.5.11`）で宣言し、プロジェクトは UniTask を Git URL で入れる | 解決される。プロジェクトが直接入れたものが使われる |
| 同じ `package.json` で、プロジェクトに UniTask を入れない | パッケージの解決が `Package [com.cysharp.unitask@2.5.11] cannot be found` で止まる |
| 1 つのローカルのパッケージを 2 つのプロジェクトが共有し、片方でコンパイルした DLL を、もう片方でビルドした Windows の Player が読む | 読める。DLL の中の `MonoBehaviour` と `ScriptableObject` も、パッケージの型を継承したものを含めて解決される（Mono と、実験的な CoreCLR の両方） |
| 上の Player が、パッケージに後から足した型を知らない古いビルドである | その型を使うアセットが null になり、ログに `could not be instantiated` が 1 行出るだけである |

最後の行は、拡張を読む前に SDK の版を照合する必要があることを示す。照合はこの変更の外である。

## Goals / Non-Goals

**Goals:**

- アプリと、拡張の作者のプロジェクトが、同じソースから、同じ名前の約束のアセンブリを得る。
- これから作る、拡張に見せる約束を、最初からパッケージの中に置ける。
- 今ある使う側とテストを、1 行も書き換えない。

**Non-Goals:**

- SDK を別のリポジトリに分けること。
- 約束の形を安定させること。型もメンバーも、この変更では足さず、減らさない。
- 拡張に見せたくないものを隠す仕組みを作ること。

## Decisions

### 1. このリポジトリの `Packages/` に、埋め込みのパッケージとして置く

```
Packages/
  manifest.json                         (not changed)
  com.notelm.homunculus.sdk/
    package.json
    .editorconfig
    Runtime/
      Memory/   Hmcs.Memory.asmdef, *.cs    <-- from Assets/Scripts/Memory/Src
      Llm/      Hmcs.Llm.asmdef, *.cs       <-- from Assets/Scripts/Llm/Src

Assets/Scripts/
  Memory/Sqlite, Memory/Tests, Llm/OpenAI, Llm/Tests, Planning, App   (stay)
```

- Unity は、`Packages/` の直下にある、`package.json` を持つフォルダーをパッケージとして読む。`Packages/manifest.json` には足さない。
- 約束と実装が同じリポジトリにあるので、約束を変える変更と、それに合わせる実装の変更を、1 つのコミットにできる。
- 拡張の作者は、`?path=Packages/com.notelm.homunculus.sdk` を付けた Git URL か、ローカルのパスで入れる。UniTask と UniVRM を、このリポジトリが入れているのと同じ形である。

採らなかった案:

- **別のリポジトリにして、サブモジュールや Git URL で入れる。** 約束と実装を 1 つのコミットで変えられない。約束がまだ毎日変わる今は、手間のほうが大きい。
- **`Assets/Scripts/` に置いたまま、SDK を DLL に書き出して配る。** 書き出す手順が要り、配った DLL とアプリのソースが食い違う余地ができる。作者はソースと説明の文を読めなくなる。

### 2. 1 つのパッケージに、アセンブリを分けたまま入れる

`Hmcs.Memory` と `Hmcs.Llm` は、名前も、参照も、名前空間も変えない。asmdef は書き換えない。

採らなかった案:

- **1 つのアセンブリ `Hmcs.Sdk` にまとめる。** 参照している asmdef をすべて書き換えることになる。名前空間をアセンブリの名前と同じにする決まりにも合わなくなる。記憶の約束が AI への頼み方を知らない、という今の向きを、コンパイラに確かめさせられなくなる。
- **約束ごとに別のパッケージにする。** 作者が入れるものが増え、版をそろえる手間ができる。

### 3. フォルダーを、`.meta` ごと移す

- `Assets/Scripts/Memory/Src` を `Runtime/Memory` に、`Assets/Scripts/Llm/Src` を `Runtime/Llm` に、`git mv` で移す。フォルダーの `.meta`（`Src.meta`）も、`Memory.meta` と `Llm.meta` として移す。
- ファイルの GUID を変えない。asmdef を GUID で参照している所はないが、変えないでおけば、移動のほかに差分が出ないことを `git status` で確かめられる。
- `package.json` と `Runtime` フォルダーの `.meta` は、Unity が作ったものをコミットする。

### 4. UniTask への依存を、版の番号で宣言する

```json
{
  "name": "com.notelm.homunculus.sdk",
  "version": "0.1.0",
  "displayName": "Homunculus SDK",
  "description": "Homunculus の拡張（MOD）を作るための約束。",
  "unity": "6000.7",
  "dependencies": {
    "com.cysharp.unitask": "2.5.11"
  }
}
```

- 公開のメソッドが `UniTask` を返すので、作者のプロジェクトにも UniTask が要る。
- UPM のパッケージは、依存に Git URL を書けない。版の番号で書くと、プロジェクトが Git URL で直接入れた UniTask が使われる。入れていなければ、足りないパッケージの名前と版が分かるエラーで止まる。どちらも Context の表のとおり確かめた。
- 版は、`Packages/manifest.json` が UniTask を入れているタグ（`2.5.11`）と同じにする。

採らなかった案:

- **依存を宣言しない。** UniTask がないと、`Cysharp` の名前空間が見つからないというコンパイルエラーになる。何をどの版で入れればよいかが、エラーから分からない。

### 5. 版は 0.1.0 から始め、0.x の間は互換を約束しない

- 約束は作って日が浅く、道具の呼び出しや記憶を足すときに変わる。0.x の間は、型やメンバーを変えてよいことにする。
- 拡張は、約束を呼ぶだけにする。拡張が実装した保存先や接続先をアプリが受け取る口は、作らない。そうしておけば、インターフェースにメンバーを足しても、拡張は壊れない。
- この変更は、型もメンバーも足さないので、この決まりを守らせるコードはない。次の変更からの決まりとして、ここに書く。

### 6. `.editorconfig` を、パッケージにも置く

`Assets/Scripts/.editorconfig` は `root = true` で、`Assets/Scripts/` の下にしか効かない。同じ中身のファイルを、パッケージのフォルダーにも置く。`.claude/rules/csharp.md` の `.editorconfig` の節に、2 か所にあることと、片方を変えたらもう片方も変えることを書く。

採らなかった案:

- **リポジトリの根に 1 つだけ置く。** `Library/PackageCache/` にある、ほかの人のコードまで範囲に入る。対象のフォルダーを絞る書き方が Rider でどう効くかは、確かめていない。

### 7. テストは動かさない

テストは `Assets/Scripts/Memory/Tests/` と `Assets/Scripts/Llm/Tests/` に残す。約束のアセンブリを名前で参照しているので、書き換えなくてよい。パッケージの中に置くと、`Packages/manifest.json` に `testables` を足すことになり、拡張の作者にもテストが配られる。

## Risks / Trade-offs

- [`Packages/` の下のフォルダーが自動で読まれることを、このプロジェクトでは確かめていない] → 最初のタスクで、`package.json` だけを置いて確かめる。読まれなければ、`Packages/manifest.json` に `file:` で足す。
- [Rider が、新しい置き場所の名前空間を、違うものとして警告する] → 実装で起きた。Rider は `Assets`、`Scripts`、`Src` を名前空間に数えないが、`Packages`、パッケージのフォルダー、`Runtime` は数えるので、`Hmcs.Packages.com.notelm.homunculus.sdk.Runtime.Memory` を求める。`rootNamespace` を変えても、この 3 つは頭に付いたままで直らない。`homunculus.sln.DotSettings`（共有の設定）で、この 3 つのフォルダーを名前空間に数えないようにする。Rider が設定を読み直したあと、移した 18 個のファイルに名前空間の警告がないことを確かめた。
- [Unity が `.meta` を作り直して、GUID が変わるかもしれない] → `.meta` を一緒に移し、`git status` で、移したファイルがどれも名前の変更だけになっていることを確かめる。
- [公開の型が、そのまま拡張に見える。保存の操作も、AI への頼みも含む] → コードを含む拡張はアプリと同じ権限で動くので、見せても守りは減らない。見せる範囲を狭めたくなったら、0.x のうちに変える。
- [UniTask の版が、`Packages/manifest.json` と `package.json` の 2 か所にある] → タスクで、同じであることを確かめる。UniTask を上げるときは、両方を変える。
- [`.editorconfig` が 2 つになり、片方だけを変えるおそれがある] → `.claude/rules/csharp.md` に書く。中身が同じであることを、タスクで確かめる。
- [macOS では確かめていない] → 置き場所を変えるだけで、コードは変えない。拡張の読み込みを macOS で確かめる件は、`PRODUCT.md` に残っている。

## Migration Plan

保存するデータも、表の形も変えない。戻すときは、この変更のコミットを取り消すだけでよい。

## Open Questions

- 約束を変えたときに、版のどの桁を上げるか。アプリが拡張の SDK の版を照合する処理を作るときに決める。
- SDK を Git URL で配るときの、タグの付け方。配り方を決めるときに決める。
