# I-Synergy Framework Mathematics

## Reading `.mat` and `.npy` files

The readers check declared lengths and dimensions against the data before allocating and throw `InvalidDataException` when they do not match. `MatReader.MaxDecompressedBytes` (default 256 MiB) limits the data decompressed from one `.mat` file, and `NpyFormat.MaxNonSeekableStreamBytes` limits `.npy` data read from a stream that cannot seek. Raise them only for trusted files.
