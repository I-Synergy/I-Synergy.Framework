# I-Synergy Framework KeyVault OpenBao

## Paths and mount points

Paths and mount points are validated before a request is sent. Empty, `.` and `..` segments (so also a leading or
trailing slash) and the characters `%`, `?`, `#`, `\` and control characters throw `ArgumentException`.
`ListPathsAsync` also accepts an empty path (the root) and one trailing slash.
