using ISynergy.Framework.Core.Extensions;
using Microsoft.Extensions.ObjectPool;
using System.Collections;
using System.Text;
using System.Text.RegularExpressions;


namespace ISynergy.Framework.Core.Extensions;

/// <summary>
/// Extension methods for Exception objects.
/// </summary>
public static class ExceptionExtensions
{
    /// <summary>
    /// Defines the verbosity level for exception messages
    /// </summary>
    public enum ExceptionVerbosityLevels
    {
        /// <summary>
        /// Minimal information (type and message only)
        /// </summary>
        Minimal,

        /// <summary>
        /// Standard information (includes inner exceptions)
        /// </summary>
        Standard,

        /// <summary>
        /// Full information (includes stack trace and all details)
        /// </summary>
        Full
    }

    // StringBuilder pool to reduce allocations
    private static readonly ObjectPool<StringBuilder> _builderPool =
        new DefaultObjectPool<StringBuilder>(new StringBuilderPooledObjectPolicy());

    private static readonly TimeSpan _regexTimeout = TimeSpan.FromMilliseconds(100);

    // Input is scanned in overlapping windows, so that the time limit applies to a bounded amount of text and a value
    // on a window boundary is still seen whole. The overlap must exceed the longest possible match.
    private const int SanitizeWindowLength = 16_000;
    private const int SanitizeWindowOverlap = 6_000;

    private const string SecretKeys =
        "password|passwd|pwd|pass|access[_-]?token|refresh[_-]?token|id[_-]?token|token|client[_-]?secret|" +
        "secret[_-]?key|secret|x-api-key|api[_-]?key|private[_-]?key|AccountKey|SharedAccessKey|" +
        "SharedAccessSignature|SharedSecret|sig";

    private const RegexOptions PatternOptions = RegexOptions.Compiled | RegexOptions.IgnoreCase;

    // Patterns for sensitive data that should be sanitized. A group named "value" marks the part that is redacted;
    // without it, everything after the first ':' or '=' of the match is redacted.
    // IMPORTANT: all quantifiers on values must be bounded to avoid runaway backtracking.
    private static readonly Regex[] _sensitivePatterns =
    [
        // Connection strings — keywords followed by = value.
        // \b prevents partial matches (e.g. "ServerName" matching "Server").
        new Regex(@"\b(ConnectionString|Connection\s+String|Data\s+Source|Server|Initial\s+Catalog|Database|User\s+ID|User\s+Id|UID|Pwd|Password|Integrated\s+Security|Trusted_Connection)\s*=\s*[^;,\s]{1,4000}", PatternOptions, _regexTimeout),
        // Passwords and tokens — key:value or key=value pairs.
        // Longer alternatives come first so "password" is tried before the prefix "pass".
        new Regex(@"\b(password|passwd|accesstoken|pass|token|bearer|apikey|secret|pwd|key)\s*[:=]\s*['""]?[^'""\s]{1,4000}['""]?", PatternOptions, _regexTimeout),
        // OAuth, storage account and shared access credentials.
        new Regex(@"\b(?:access[_-]?token|refresh[_-]?token|id[_-]?token|client[_-]?secret|AccountKey|SharedAccessKey|SharedSecret|sig)\s*[:=]\s*(?<value>[^'""\s;,&]{1,4000})", PatternOptions, _regexTimeout),
        new Regex(@"\bSharedAccessSignature\s*=\s*(?<value>[^'""\s;]{1,4000})", PatternOptions, _regexTimeout),
        // Bearer credentials in authorization headers. Short plain words are left alone ("Bearer authentication").
        new Regex(@"\bBearer\s+(?<value>(?![A-Za-z]{1,19}(?![A-Za-z0-9._~+/=-]))[A-Za-z0-9._~+/=-]{8,4000})", PatternOptions, _regexTimeout),
        // Quoted values, which may contain spaces and separators.
        new Regex(@"\b(?:" + SecretKeys + @"|key|User\s+ID|UID|ConnectionString)\s*[:=]\s*(?:""[^""\r\n]{0,4000}""|'[^'\r\n]{0,4000}')", PatternOptions, _regexTimeout),
        // Quoted keys, as in JSON, including JSON that is itself escaped inside a string.
        new Regex(@"\\?[""'](?:" + SecretKeys + @")\\?[""']\s*[:=]\s*(?:\\""(?<value>[^""\\]{0,4000})\\""|""(?<value>(?:[^""\\]|\\.){0,4000})""|'(?<value>[^'\\]{0,4000})'|(?<value>[^\s,;{}\[\]""'\\]{1,4000}))", PatternOptions, _regexTimeout),
        // API keys and secrets — base64-looking values.
        new Regex(@"\b(api[_-]?key|secret[_-]?key|private[_-]?key|public[_-]?key)\s*[:=]\s*['""]?[A-Za-z0-9+/=]{20,500}['""]?", PatternOptions, _regexTimeout),
        // JWT tokens — three base64url segments separated by dots.
        // {10,200} upper bound per segment prevents catastrophic backtracking when
        // "eyJ" appears but no valid JWT follows (e.g. in long stack traces).
        new Regex(@"\b(eyJ[A-Za-z0-9_-]{10,200}\.[A-Za-z0-9_-]{10,200}\.[A-Za-z0-9_-]{10,200})", PatternOptions, _regexTimeout),
        // File paths with usernames (Windows)
        new Regex(@"(C:\\Users\\)[^\\]{1,200}", PatternOptions, _regexTimeout),
        // File paths with usernames (Unix)
        new Regex(@"(/home/|/Users/)[^/]{1,200}", PatternOptions, _regexTimeout),
    ];

    private const string SanitizedValue = "[REDACTED]";
    private static readonly char[] anyOf = new[] { ':', '=' };

    /// <summary>
    /// Sanitizes a string by removing or masking sensitive information.
    /// </summary>
    /// <param name="input">The input string to sanitize.</param>
    /// <returns>Sanitized string with sensitive data replaced.</returns>
    /// <remarks>
    /// Input of any length is sanitized. A part of the input that cannot be scanned within the time limit is
    /// replaced entirely.
    /// </remarks>
    public static string SanitizeSensitiveData(string input)
    {
        if (string.IsNullOrEmpty(input))
            return input;

        var redactions = new List<(int Start, int End, string Text)>();

        for (var start = 0; ; start += SanitizeWindowLength - SanitizeWindowOverlap)
        {
            var length = Math.Min(SanitizeWindowLength, input.Length - start);
            CollectRedactions(input.Substring(start, length), start, redactions);

            if (start + length >= input.Length)
                break;
        }

        return redactions.Count == 0 ? input : ApplyRedactions(input, redactions);
    }

    private static void CollectRedactions(string window, int offset, List<(int Start, int End, string Text)> redactions)
    {
        foreach (var pattern in _sensitivePatterns)
        {
            try
            {
                foreach (Match match in pattern.Matches(window))
                    redactions.Add(GetRedaction(match, offset));
            }
            catch (RegexMatchTimeoutException)
            {
                // What could not be scanned cannot be shown to be safe.
                redactions.Add((offset, offset + window.Length, SanitizedValue));
                return;
            }
        }
    }

    private static (int Start, int End, string Text) GetRedaction(Match match, int offset)
    {
        var start = offset + match.Index;
        var end = start + match.Length;

        var value = match.Groups["value"];
        if (value.Success)
            return (offset + value.Index, offset + value.Index + value.Length, SanitizedValue);

        // Preserve the key part but redact the value
        var separator = match.Value.IndexOfAny(anyOf);
        if (separator > 0 && separator < match.Length - 1)
            return (start + separator + 1, end, " " + SanitizedValue);

        return (start, end, SanitizedValue);
    }

    // Replaces the union of the ranges; where ranges overlap, the text of the one that starts first is used.
    private static string ApplyRedactions(string input, List<(int Start, int End, string Text)> redactions)
    {
        redactions.Sort((left, right) => left.Start != right.Start ? left.Start.CompareTo(right.Start) : right.End.CompareTo(left.End));

        var result = new StringBuilder(input.Length);
        var copied = 0;
        var current = redactions[0];

        foreach (var next in redactions.Skip(1))
        {
            if (next.Start < current.End)
            {
                current.End = Math.Max(current.End, next.End);
                continue;
            }

            result.Append(input, copied, current.Start - copied).Append(current.Text);
            copied = current.End;
            current = next;
        }

        result.Append(input, copied, current.Start - copied).Append(current.Text);
        result.Append(input, current.End, input.Length - current.End);

        return result.ToString();
    }

    /// <summary>
    /// Provides full stack trace for the exception that occurred.
    /// </summary>
    /// <param name="exception">Exception object.</param>
    /// <param name="environmentStackTrace">Environment stack trace, for pulling additional stack frames.</param>
    /// <param name="verbosity">The level of detail to include in the output.</param>
    /// <param name="includeEnvironmentStack">Whether to include the environment stack trace.</param>
    /// <param name="sanitizeSensitiveData">Whether to sanitize sensitive data from the output.</param>
    /// <returns>Formatted exception message with stack trace</returns>
    public static string ToMessage(
        this Exception exception,
        string environmentStackTrace,
        ExceptionVerbosityLevels verbosity = ExceptionVerbosityLevels.Full,
        bool includeEnvironmentStack = true,
        bool sanitizeSensitiveData = true)
    {
        if (exception == null)
            return string.Empty;

        var sb = _builderPool.Get();
        try
        {
            // Add exception type and message
            var exceptionMessage = sanitizeSensitiveData ? SanitizeSensitiveData(exception.Message) : exception.Message;
            sb.AppendLine($"Exception type: {exception.GetType().FullName}");
            sb.AppendLine($"Message: {exceptionMessage}");

            if (verbosity >= ExceptionVerbosityLevels.Standard)
                AppendStandardDetails(sb, exception, verbosity, sanitizeSensitiveData);

            if (verbosity == ExceptionVerbosityLevels.Full)
                AppendStackTrace(sb, exception, environmentStackTrace, includeEnvironmentStack, sanitizeSensitiveData);

            var result = sb.ToString();
            return sanitizeSensitiveData ? SanitizeSensitiveData(result) : result;
        }
        finally
        {
            sb.Clear();
            _builderPool.Return(sb);
        }
    }

    /// <summary>
    /// Appends the data, specialized information and inner exception details of an exception.
    /// </summary>
    private static void AppendStandardDetails(StringBuilder sb, Exception exception, ExceptionVerbosityLevels verbosity, bool sanitizeSensitiveData)
    {
        AppendExceptionData(sb, exception.Data, sanitizeSensitiveData);

        AppendSpecializedExceptionInfo(sb, exception);

        // Handle AggregateException specially
        if (exception is AggregateException aggregateException)
            AppendAggregateException(sb, aggregateException, verbosity, sanitizeSensitiveData);
        else if (exception.InnerException is not null)
            AppendInnerExceptions(sb, exception.InnerException, verbosity, sanitizeSensitiveData);
    }

    /// <summary>
    /// Appends the entries of an exception's <c>Data</c> dictionary, when there are any.
    /// </summary>
    private static void AppendExceptionData(StringBuilder sb, IDictionary data, bool sanitizeSensitiveData)
    {
        if (data.Count == 0)
            return;

        sb.AppendLine("Exception Data:");
        foreach (DictionaryEntry entry in data)
        {
            var value = entry.Value?.ToString() ?? string.Empty;
            if (sanitizeSensitiveData)
                value = SanitizeSensitiveData(value);
            sb.AppendLine($"  {entry.Key}: {value}");
        }
    }

    /// <summary>
    /// Appends the stack trace of the exception, optionally followed by the environment stack frames.
    /// </summary>
    private static void AppendStackTrace(StringBuilder sb, Exception exception, string environmentStackTrace, bool includeEnvironmentStack, bool sanitizeSensitiveData)
    {
        var stackTrace = exception.StackTrace ?? string.Empty;
        if (sanitizeSensitiveData)
            stackTrace = SanitizeSensitiveData(stackTrace);

        var stackTraceLines = GetStackTraceLines(stackTrace);

        if (includeEnvironmentStack && !string.IsNullOrEmpty(environmentStackTrace))
        {
            var envStackTrace = sanitizeSensitiveData ? SanitizeSensitiveData(environmentStackTrace) : environmentStackTrace;
            stackTraceLines.AddRange(GetEnvironmentStackTraceLines(envStackTrace));
        }

        if (stackTraceLines.Count > 0)
        {
            sb.AppendLine("Stack trace:");
            sb.AppendLine(string.Join(Environment.NewLine, stackTraceLines));
        }
    }

    /// <summary>
    /// Adds specialized information for specific exception types.
    /// </summary>
    /// <param name="sb">The StringBuilder to append to.</param>
    /// <param name="exception">The exception to process.</param>
    private static void AppendSpecializedExceptionInfo(StringBuilder sb, Exception exception)
    {
        if (exception is HttpRequestException httpEx)
        {
            sb.AppendLine($"Status Code: {httpEx.StatusCode}");
        }

        // Special handling for StackOverflowException
        // Note: This won't catch StackOverflowException at runtime, but can help with post-mortem analysis
        // when the exception type is known but was not caught (e.g., from logs or crash reports)
        else if (exception is StackOverflowException)
        {
            sb.AppendLine("WARNING: StackOverflowException detected - this typically indicates infinite recursion or extremely deep call stacks");
            sb.AppendLine("This exception cannot be caught at runtime and will terminate the process");
            sb.AppendLine("HResult: 0x800703E9");
        }
    }

    /// <summary>
    /// Appends inner exception details with a recursion limit.
    /// </summary>
    /// <param name="sb">The StringBuilder to append to.</param>
    /// <param name="innerException">The inner exception to process.</param>
    /// <param name="verbosity">The level of detail to include.</param>
    /// <param name="sanitizeSensitiveData">Whether to sanitize sensitive data.</param>
    /// <param name="currentDepth">Current recursion depth.</param>
    /// <param name="maxDepth">Maximum recursion depth.</param>
    private static void AppendInnerExceptions(
        StringBuilder sb,
        Exception innerException,
        ExceptionVerbosityLevels verbosity,
        bool sanitizeSensitiveData = true,
        int currentDepth = 0,
        int maxDepth = 10)
    {
        if (innerException == null)
            return;

        if (currentDepth >= maxDepth)
        {
            sb.AppendLine("(Maximum recursion depth reached for inner exceptions)");
            return;
        }

        var innerMessage = sanitizeSensitiveData ? SanitizeSensitiveData(innerException.Message) : innerException.Message;
        sb.AppendLine($"Inner exception: {innerException.GetType().FullName}");
        sb.AppendLine($"Message: {innerMessage}");

        if (verbosity == ExceptionVerbosityLevels.Full)
            AppendExceptionData(sb, innerException.Data, sanitizeSensitiveData);

        if (innerException.InnerException is not null)
            AppendInnerExceptions(sb, innerException.InnerException, verbosity, sanitizeSensitiveData, currentDepth + 1, maxDepth);
    }

    /// <summary>
    /// Gets a list of stack frame lines, as strings.
    /// </summary>
    /// <param name="stackTrace">Stack trace string.</param>
    private static List<string> GetStackTraceLines(string stackTrace) =>
        stackTrace?.Split(new[] { Environment.NewLine }, StringSplitOptions.None).ToList() ?? new List<string>();

    /// <summary>
    /// Gets a list of stack frame lines from the environment stack trace.
    /// </summary>
    /// <param name="fullStackTrace">Full stack trace, including external code.</param>
    private static List<string> GetEnvironmentStackTraceLines(string fullStackTrace)
    {
        if (string.IsNullOrEmpty(fullStackTrace))
            return new List<string>();

        return GetStackTraceLines(fullStackTrace);
    }

    /// <summary>
    /// Appends information about an AggregateException to the StringBuilder.
    /// </summary>
    /// <param name="sb">The StringBuilder to append to.</param>
    /// <param name="aggregateException">The AggregateException to process.</param>
    /// <param name="verbosity">The level of detail to include.</param>
    /// <param name="sanitizeSensitiveData">Whether to sanitize sensitive data.</param>
    private static void AppendAggregateException(
        StringBuilder sb,
        AggregateException aggregateException,
        ExceptionVerbosityLevels verbosity,
        bool sanitizeSensitiveData = true)
    {
        sb.AppendLine($"AggregateException with {aggregateException.InnerExceptions.Count} inner exceptions:");

        for (int i = 0; i < aggregateException.InnerExceptions.Count; i++)
        {
            var innerEx = aggregateException.InnerExceptions[i];
            var innerMessage = sanitizeSensitiveData ? SanitizeSensitiveData(innerEx.Message) : innerEx.Message;
            sb.AppendLine($"--- Inner Exception {i + 1} ---");
            sb.AppendLine($"Type: {innerEx.GetType().FullName}");
            sb.AppendLine($"Message: {innerMessage}");

            if (verbosity == ExceptionVerbosityLevels.Full && !string.IsNullOrEmpty(innerEx.StackTrace))
            {
                var stackTrace = sanitizeSensitiveData ? SanitizeSensitiveData(innerEx.StackTrace) : innerEx.StackTrace;
                sb.AppendLine("Stack trace:");
                sb.AppendLine(stackTrace);
            }
        }
    }
}
