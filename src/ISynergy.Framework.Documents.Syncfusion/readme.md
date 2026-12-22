# I-Synergy Framework Documents Syncfusion

## Spreadsheet values

A value that starts with `=` is written to the sheet as text. Set `SpreadsheetRequest<T>.AllowFormulas` to `true` to
write it as a formula, only when the whole data set is trusted.

## Telemetry

`AddDocumentsIntegration` disables Syncfusion usage telemetry for the whole process
(`Syncfusion.Telemetry.Telemetry.Disable()`). To leave it as Syncfusion configures it, set
`SyncfusionLicenseOptions:EnableTelemetry` to `true`. Applications that use other Syncfusion packages without this
registration must disable telemetry themselves.
