# I-Synergy Framework IO

## Plain-text detection

`DetectType` reports readable content that matches no signature as plain text only when the requested extension is a
text type (for example `txt`, `csv`, `json`, `xml`, `html`, `md`, or a defined type with a `text/*` MIME type). For any
other extension it returns `null`. Set `AllowTextFallbackForAnyExtension` to `true` to report plain text for every
extension.
