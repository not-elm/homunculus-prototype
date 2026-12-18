# Tasks

C# は `.claude/rules/csharp.md` に従う。ただし、この変更は C# の中身を書き換えない。コンパイルは `unity command script recompile` と `unity command script recompile_status`、テストは `unity command test run` で確かめる。プレイモードとプレイヤーのテストは `ProjectSettings/` などを書き換えることがあるので、前後で `git status` を比べ、変わっていたら元に戻す。テストの実行が、保存していないシーンのために断られたときは、`--save` を付けずに利用者に知らせる。

## 1. パッケージを作る

- [x] 1.1 エディットモードのテストを実行し、通った件数を控える。あとで、移す前と同じ件数であることを確かめるのに使う
- [x] 1.2 `Packages/com.notelm.homunculus.sdk/package.json` を、design.md の 4 の中身で作る。Unity がパッケージとして読み、Package Manager の一覧に版 0.1.0 で出ることを確かめる。読まれなければ、design.md の Risks のとおり `Packages/manifest.json` に `file:` で足す
- [x] 1.3 `package.json` の UniTask の版が、`Packages/manifest.json` が UniTask を入れているタグと同じであることを確かめる

## 2. 約束を移す

- [x] 2.1 `Assets/Scripts/Memory/Src` を `Packages/com.notelm.homunculus.sdk/Runtime/Memory` に、フォルダーの `.meta` も含めて `git mv` で移す。コンパイルがエラーなしで終わり、`git status` で、移したファイルがどれも名前の変更だけになっていることを確かめる
- [x] 2.2 `Assets/Scripts/Llm/Src` を `Packages/com.notelm.homunculus.sdk/Runtime/Llm` に、同じように移す。コンパイルがエラーなしで終わり、`git status` で、移したファイルがどれも名前の変更だけになっていることを確かめる
- [x] 2.3 エディットモードのテストを実行し、すべて通って、件数が 1.1 で控えたものと同じであることを確かめる
- [x] 2.4 `Packages/com.notelm.homunculus.sdk/Runtime/` の C# を Rider で検査し、名前空間の警告がないことを確かめる。警告が出たら、design.md の Risks のとおり `homunculus.sln.DotSettings` で手当てし、警告が消えることを確かめる

## 3. 開発の決まりを合わせる

- [x] 3.1 `Assets/Scripts/.editorconfig` を `Packages/com.notelm.homunculus.sdk/.editorconfig` に写し、2 つの中身が同じであることを確かめる。パッケージの中のファイルに `private` を書いたメンバーを一時的に足して、Rider が警告することを確かめる。足したものは残さない
- [x] 3.2 `.claude/rules/csharp.md` の `.editorconfig` の節を、design.md の 6 のとおりに直す。書いた 2 つのパスに、ファイルがあることを確かめる

## 4. 拡張の作者の側から確かめる

リポジトリの外の、使い捨ての Unity プロジェクトで行う。隣のフォルダー `hmcs-mod-spike/sdk-check` を使い回してよい。そのときは、写しではなく、このリポジトリのパッケージをローカルのパスで参照するように直す。

- [x] 4.1 パッケージと UniTask だけを入れたプロジェクトで、ペルソナの保存、計画の保存、言語モデル、埋め込みのモデルを受け取り、ペルソナの一覧を読んで AI に文章を頼むコードが、エラーなしでコンパイルできることを確かめる（仕様の「SDK と依存だけのプロジェクト」「実装のないプロジェクト」「拡張のコードから約束を使う」）
- [x] 4.2 同じプロジェクトから UniTask を外して開き、足りないパッケージの名前と版が出るエラーになることを確かめる（仕様の「依存が足りないプロジェクト」）
- [x] 4.3 4.1 でできた DLL が参照するアセンブリの名前を調べ、約束のアセンブリの名前が `Hmcs.Memory` と `Hmcs.Llm` で、このリポジトリの asmdef の名前と一致することを確かめる（仕様の「拡張の DLL の参照」）

## 5. 通しの確認

- [x] 5.1 エディットモードとプレイモードのすべてのテストを続けて実行し、失敗が 0 件で、コンパイルの警告とコンソールのエラーがないことを確かめる
- [x] 5.2 `Tests/Player` を Windows のプレイヤーの中で動かし、すべて通ることを確かめる。パッケージに移したアセンブリが、プレイヤーにも入ることの確認になる。ここで動かせないときは、利用者に実行を頼む
- [x] 5.3 `git status` で、移したファイル、パッケージの新しいファイル、`Packages/packages-lock.json`、`homunculus.sln.DotSettings`、`.claude/rules/csharp.md`、この変更の文書のほかに、この変更による変更がないことを確かめる
