# I-Synergy Framework Storage Azure

## Returned URIs

Upload and update return the blob URI without a query string, so a shared access signature from the connection string
is not handed out with the address. Set `AzureStorageOptions:IncludeQueryInReturnedUri` to `true` to keep it.
