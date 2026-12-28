# 埋め込みの参照の値

`ruri-reference.json` は、元のモデルを onnxruntime で動かして作った値である。テストは、アプリの値がこれと同じことを確かめる。

- モデル: `onnx-community/ruri-v3-30m-ONNX` の `1b41a27f31213fc55a9c4653c067770e39406408` の `onnx/model.onnx`
- 文字の区切りの表: `cl-nagoya/ruri-v3-30m` の `24899e5de370b56d179604a007c0d727bf144504` の `tokenizer.json`
- 使ったもの: Python の onnxruntime 1.32.0、tokenizers 1.0.1（2026-12-28）

1 件の中身:

- `kind`: 頭に付けた文。`document` は「検索文書: 」、`query` は「検索クエリ: 」
- `text`: 頭書きを付ける前の文
- `ids`: 頭書きを付けた文の、区切りの番号。初めの 1 と終わりの 2 は、モデルの決まりの印
- `vector`: モデルの出力を、すべての区切りについて平均し、長さを 1 にそろえて、小数第 7 位までで丸めたもの
