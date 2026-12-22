# I-Synergy Framework OpenTelemetry for Sentry

`AddSentryExporter` applies your options action to the options the SDK starts with, including `SetBeforeSend`. Error and
Critical log records are sent as Sentry events without their attributes. Attributes become tags when `SendDefaultPii`
is `true`, or with `AddSentryExporter(configure, includeLogAttributes: true)`.
