using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.Core.Extensions
{
    [TestClass]
    public class ExceptionExtensionsTests
    {
        [TestMethod]
        public void ToMessage_ReturnsCorrectLogMessage()
        {
            string? logMessage = null;
            string? stackTrace = null;

            // Arrange
            try
            {
                throw new Exception("Test Exception");
            }
            catch (Exception ex)
            {
                stackTrace = Environment.StackTrace;
                logMessage = ex.ToMessage(stackTrace);
            }

            Assert.IsNotNull(logMessage);
            Assert.Contains("Test Exception", logMessage);
            Assert.IsNotNull(stackTrace);
            Assert.Contains(stackTrace, logMessage);
        }

        [TestMethod]
        public void ToMessage_ReturnsLogMessageWithoutEnvironmentStackTrace()
        {
            // Arrange
            var exception = new Exception("Test Exception");
            var environmentStackTrace = "";

            // Act
            var logMessage = exception.ToMessage(environmentStackTrace);

            // Assert
            Assert.Contains(exception.Message, logMessage);
            Assert.IsTrue(string.IsNullOrEmpty(environmentStackTrace));
            Assert.Contains(environmentStackTrace, logMessage);
        }

        [TestMethod]
        public void ToMessage_ReturnsLogMessageWithNullEnvironmentStackTrace()
        {
            // Arrange
            var exception = new Exception("Test Exception");
            string? environmentStackTrace = null;

            // Act
            var logMessage = exception.ToMessage(environmentStackTrace!);

            // Assert
            Assert.Contains(exception.Message, logMessage);
            Assert.IsTrue(string.IsNullOrEmpty(environmentStackTrace));
        }

        #region SanitizeSensitiveData

        [TestMethod]
        public void SanitizeSensitiveData_NullInput_ReturnsNull()
        {
            var result = ExceptionExtensions.SanitizeSensitiveData(null!);
            Assert.IsNull(result);
        }

        [TestMethod]
        public void SanitizeSensitiveData_EmptyInput_ReturnsEmpty()
        {
            var result = ExceptionExtensions.SanitizeSensitiveData(string.Empty);
            Assert.AreEqual(string.Empty, result);
        }

        [TestMethod]
        public void SanitizeSensitiveData_NoSensitiveData_ReturnsUnchanged()
        {
            const string input = "This is a normal error message with no secrets.";
            var result = ExceptionExtensions.SanitizeSensitiveData(input);
            Assert.AreEqual(input, result);
        }

        [TestMethod]
        public void SanitizeSensitiveData_LargeInput_IsStillSanitized()
        {
            var input = new string('x', 65_000) + " ConnectionString=my-db-connection-value";

            var result = ExceptionExtensions.SanitizeSensitiveData(input);

            Assert.DoesNotContain("my-db-connection-value", result);
            Assert.Contains("[REDACTED]", result);
        }

        [TestMethod]
        [DataRow(9_990)]
        [DataRow(15_990)]
        [DataRow(19_995)]
        [DataRow(127_990)]
        public void SanitizeSensitiveData_ValueAtInternalBoundary_IsFullyRedacted(int position)
        {
            var value = string.Concat(Enumerable.Repeat("v4lue", 40));
            var input = new string('.', position) + " password=" + value + " " + new string('.', 20_000);

            var result = ExceptionExtensions.SanitizeSensitiveData(input);

            Assert.DoesNotContain("v4lue", result);
        }

        [TestMethod]
        [DataRow("Authorization: Bearer 0paqueT0kenValue", "0paqueT0kenValue")]
        [DataRow("{\"password\":\"sample value\"}", "sample value")]
        [DataRow("{ \"client_secret\" : \"abc123value\" }", "abc123value")]
        [DataRow("{\\\"refresh_token\\\":\\\"abc123value\\\"}", "abc123value")]
        [DataRow("Password='my sample phrase'", "sample phrase")]
        [DataRow("password=\"my sample phrase\"", "sample phrase")]
        [DataRow("access_token=abc123value", "abc123value")]
        [DataRow("refresh_token=abc123value&x=1", "abc123value")]
        [DataRow("client_secret=abc123value", "abc123value")]
        [DataRow("AccountName=a;AccountKey=QUJDREVGR0hJSktM==;", "QUJDREVG")]
        [DataRow("Endpoint=sb://a/;SharedAccessSignature=sv=1&se=2&sig=abc123value;", "abc123value")]
        [DataRow("https://a/b?sv=1&sig=abc123value%3D&se=2", "abc123value")]
        public void SanitizeSensitiveData_CredentialFormats_AreRedacted(string input, string value)
        {
            var result = ExceptionExtensions.SanitizeSensitiveData(input);

            Assert.DoesNotContain(value, result);
            Assert.Contains("[REDACTED]", result);
            Assert.AreEqual(result, ExceptionExtensions.SanitizeSensitiveData(result));
        }

        [TestMethod]
        public void SanitizeSensitiveData_JsonValue_KeepsStructure()
        {
            var result = ExceptionExtensions.SanitizeSensitiveData("{\"password\":\"sample\",\"name\":\"x\"}");

            Assert.AreEqual("{\"password\":\"[REDACTED]\",\"name\":\"x\"}", result);
        }

        [TestMethod]
        public void SanitizeSensitiveData_BearerFollowedByWord_IsUnchanged()
        {
            const string input = "Bearer authentication failed";

            Assert.AreEqual(input, ExceptionExtensions.SanitizeSensitiveData(input));
        }

        [TestMethod]
        public void SanitizeSensitiveData_InputJustUnderMaxLength_StillSanitizes()
        {
            // ~1000 chars is well under the 64,000 limit
            var padding = new string('x', 1000);
            var input = $"ConnectionString=my-secret-db-connection {padding}";

            var result = ExceptionExtensions.SanitizeSensitiveData(input);

            Assert.DoesNotContain("my-secret-db-connection", result,
                "Input under the limit should still be sanitized.");
            Assert.Contains("[REDACTED]", result);
        }

        #region Connection Strings

        [TestMethod]
        public void SanitizeSensitiveData_ConnectionString_RedactsValue()
        {
            var result = ExceptionExtensions.SanitizeSensitiveData(
                "ConnectionString=Server=localhost;Database=mydb;User ID=admin;Password=secret123");
            Assert.DoesNotContain("localhost", result);
            Assert.DoesNotContain("mydb", result);
            Assert.DoesNotContain("admin", result);
            Assert.DoesNotContain("secret123", result);
            Assert.Contains("[REDACTED]", result);
        }

        [TestMethod]
        public void SanitizeSensitiveData_DataSource_RedactsValue()
        {
            var result = ExceptionExtensions.SanitizeSensitiveData(
                "Data Source=prod-server.example.com;Initial Catalog=MyDb");
            Assert.DoesNotContain("prod-server", result);
            Assert.DoesNotContain("MyDb", result);
            Assert.Contains("[REDACTED]", result);
        }

        [TestMethod]
        public void SanitizeSensitiveData_ServerKeyword_RedactsValue()
        {
            var result = ExceptionExtensions.SanitizeSensitiveData("Server=db.internal:5432");
            Assert.DoesNotContain("db.internal", result);
            Assert.Contains("[REDACTED]", result);
        }

        [TestMethod]
        public void SanitizeSensitiveData_UserId_RedactsValue()
        {
            var result = ExceptionExtensions.SanitizeSensitiveData("User ID=firstname.lastname");
            Assert.DoesNotContain("firstname.lastname", result);
            Assert.Contains("[REDACTED]", result);
        }

        [TestMethod]
        public void SanitizeSensitiveData_IntegratedSecurity_RedactsValue()
        {
            var result = ExceptionExtensions.SanitizeSensitiveData("Integrated Security=True;Trusted_Connection=Yes");
            Assert.DoesNotContain("True", result);
            Assert.DoesNotContain("Yes", result);
            Assert.Contains("[REDACTED]", result);
        }

        [TestMethod]
        public void SanitizeSensitiveData_ServerName_NotPartialMatch()
        {
            // "ServerName" should NOT be redacted — it's not "Server" with a word boundary before =
            const string input = "The ServerName property was not set correctly.";
            var result = ExceptionExtensions.SanitizeSensitiveData(input);
            Assert.AreEqual(input, result,
                "\"ServerName\" (no =) should not be mistaken for \"Server=\".");
        }

        #endregion

        #region Passwords and Tokens

        [TestMethod]
        public void SanitizeSensitiveData_PasswordEquals_RedactsValue()
        {
            var result = ExceptionExtensions.SanitizeSensitiveData("password=MyP@ssw0rd!");
            Assert.DoesNotContain("MyP@ssw0rd!", result);
            Assert.Contains("[REDACTED]", result);
        }

        [TestMethod]
        public void SanitizeSensitiveData_PasswordColon_RedactsValue()
        {
            var result = ExceptionExtensions.SanitizeSensitiveData("password: my-secret-password");
            Assert.DoesNotContain("my-secret-password", result);
            Assert.Contains("[REDACTED]", result);
        }

        [TestMethod]
        public void SanitizeSensitiveData_Token_RedactsValue()
        {
            var result = ExceptionExtensions.SanitizeSensitiveData("token=abc123def456ghi789");
            Assert.DoesNotContain("abc123def456ghi789", result);
            Assert.Contains("[REDACTED]", result);
        }

        [TestMethod]
        public void SanitizeSensitiveData_BearerToken_RedactsValue()
        {
            var result = ExceptionExtensions.SanitizeSensitiveData("bearer=eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.xxx.yyy");
            Assert.DoesNotContain("eyJhbGci", result);
            Assert.Contains("[REDACTED]", result);
        }

        [TestMethod]
        public void SanitizeSensitiveData_ApiKey_RedactsValue()
        {
            var result = ExceptionExtensions.SanitizeSensitiveData("apikey=sk-1234567890abcdef");
            Assert.DoesNotContain("sk-1234567890abcdef", result);
            Assert.Contains("[REDACTED]", result);
        }

        [TestMethod]
        public void SanitizeSensitiveData_Secret_RedactsValue()
        {
            var result = ExceptionExtensions.SanitizeSensitiveData("secret=my-client-secret-value");
            Assert.DoesNotContain("my-client-secret-value", result);
            Assert.Contains("[REDACTED]", result);
        }

        [TestMethod]
        public void SanitizeSensitiveData_QuotedPassword_RedactsValue()
        {
            var result = ExceptionExtensions.SanitizeSensitiveData("password=\"quoted secret\"");
            Assert.DoesNotContain("quoted secret", result);
            Assert.Contains("[REDACTED]", result);
        }

        [TestMethod]
        public void SanitizeSensitiveData_PassInPassed_NotPartialMatch()
        {
            // "passed" should not trigger "pass=" because of \b boundary
            const string input = "The test passed successfully.";
            var result = ExceptionExtensions.SanitizeSensitiveData(input);
            Assert.AreEqual(input, result,
                "\"passed\" (word boundary) should not be mistaken for \"pass=\".");
        }

        [TestMethod]
        public void SanitizeSensitiveData_KeyInKeyword_NotPartialMatch()
        {
            // "keyword" should not trigger "key="
            const string input = "This is a keyword search result.";
            var result = ExceptionExtensions.SanitizeSensitiveData(input);
            Assert.AreEqual(input, result,
                "\"keyword\" should not be mistaken for \"key=\".");
        }

        #endregion

        #region API Keys

        [TestMethod]
        public void SanitizeSensitiveData_ApiKeyBase64_RedactsValue()
        {
            var result = ExceptionExtensions.SanitizeSensitiveData(
                "api_key=dGhpcyBpcyBhIHRlc3Qgc2VjcmV0IGtleSBmb3IgdW5pdCB0ZXN0aW5n");
            Assert.DoesNotContain("dGhpcyBpcyBhIHRlc3Q", result);
            Assert.Contains("[REDACTED]", result);
        }

        [TestMethod]
        public void SanitizeSensitiveData_SecretKey_RedactsValue()
        {
            var result = ExceptionExtensions.SanitizeSensitiveData(
                "secret_key=A1b2C3d4E5f6G7h8I9j0K1l2M3n4O5p6Q7r8S9t0==");
            Assert.DoesNotContain("A1b2C3d4E5f6G7h8", result);
            Assert.Contains("[REDACTED]", result);
        }

        [TestMethod]
        public void SanitizeSensitiveData_PrivateKey_RedactsValue()
        {
            var result = ExceptionExtensions.SanitizeSensitiveData(
                "private_key=MIGfMA0GCSqGSIb3DQEBAQUAA4GNADCBiQKBgQCtest1234567890abcdef==");
            Assert.DoesNotContain("MIGfMA0GCSqGSIb3DQEBAQU", result);
            Assert.Contains("[REDACTED]", result);
        }

        [TestMethod]
        public void SanitizeSensitiveData_ShortBase64_NotRedacted()
        {
            // Base64 under 20 chars should not match the API key pattern (min 20)
            const string input = "api_key=short1234567890";
            var result = ExceptionExtensions.SanitizeSensitiveData(input);
            Assert.AreEqual(input, result,
                "API key values shorter than 20 chars should not be redacted by the base64 pattern.");
        }

        #endregion

        #region JWT Tokens

        [TestMethod]
        public void SanitizeSensitiveData_JwtToken_RedactsEntireToken()
        {
            var result = ExceptionExtensions.SanitizeSensitiveData(
                "Authorization: eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiIxMjM0NTY3ODkwIiwibmFtZSI6IkpvaG4gRG9lIiwiaWF0IjoxNTE2MjM5MDIyfQ.SflKxwRJSMeKKF2QT4fwpMeJf36POk6yJV_adQssw5c");
            Assert.DoesNotContain("eyJhbGci", result);
            Assert.DoesNotContain("eyJzdWIi", result);
            Assert.DoesNotContain("SflKxw", result);
            Assert.Contains("[REDACTED]", result);
        }

        [TestMethod]
        public void SanitizeSensitiveData_MultipleJwtTokens_RedactsAll()
        {
            var result = ExceptionExtensions.SanitizeSensitiveData(
                "Token1: eyJhbGciOiJSUzI1NiJ9.eyJ1c2VyIjoiYWRtaW4ifQ.signature1 " +
                "Token2: eyJ0eXAiOiJKV1QifQ.eyJyb2xlIjoidXNlciJ9.signature2");
            Assert.DoesNotContain("eyJhbGciOiJSUzI1NiJ9", result);
            Assert.DoesNotContain("eyJ0eXAiOiJKV1QifQ", result);
            Assert.AreEqual(2, CountOccurrences(result, "[REDACTED]"));
        }

        [TestMethod]
        public void SanitizeSensitiveData_MalformedJwt_NotRedacted()
        {
            // A JWT needs exactly two dots separating three segments
            const string input = "eyJhbGciOiJIUzI1NiJ9-no-second-segment";
            var result = ExceptionExtensions.SanitizeSensitiveData(input);
            // The "eyJ" prefix is there but it's not a valid JWT format (only one dot)
            // The JWT pattern requires exactly two dots with valid segments
            Assert.Contains("eyJhbGci", result);
        }

        [TestMethod]
        public void SanitizeSensitiveData_EyJWithoutDots_NotRedacted()
        {
            // "eyJ" followed by chars but no dots — should not be treated as JWT
            // This is the exact scenario that caused the backtracking timeout
            var input = "Some base64-like data: eyJ" + new string('A', 500) + " more text";
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var result = ExceptionExtensions.SanitizeSensitiveData(input);
            sw.Stop();

            // Should complete very quickly (well under the 100ms regex timeout)
            Assert.IsLessThan(90, sw.ElapsedMilliseconds,
                $"Sanitization took {sw.ElapsedMilliseconds}ms — should be well under the 100ms timeout.");
            // The string should be returned unchanged for the base64 part
            Assert.Contains("eyJ", result);
        }

        [TestMethod]
        public void SanitizeSensitiveData_EyJWithOnlyOneDot_NotRedacted()
        {
            // "eyJ" with one dot but not two — another backtracking risk scenario.
            // IMPORTANT: avoid leading "token:" / "bearer:" etc. — those get caught
            // by the password/token pattern. Use a neutral prefix instead.
            var input = "Some data: eyJ" + new string('B', 300) + "." + new string('C', 300);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var result = ExceptionExtensions.SanitizeSensitiveData(input);
            sw.Stop();

            Assert.IsLessThan(90, sw.ElapsedMilliseconds,
                $"Sanitization took {sw.ElapsedMilliseconds}ms — should be well under the 100ms timeout.");
            // Not a valid JWT (only one dot), so eyJ should remain
            Assert.Contains("eyJ", result);
        }

        #endregion

        #region File Paths

        [TestMethod]
        public void SanitizeSensitiveData_WindowsPath_RedactsUsername()
        {
            var input = @"Error accessing C:\Users\testuser\Documents\config.json";
            var result = ExceptionExtensions.SanitizeSensitiveData(input);
            Assert.DoesNotContain("testuser", result);
            // The callback preserves "C:" (the colon triggers key:value logic) then redacts the rest
            Assert.Contains(@"C: [REDACTED]", result);
            Assert.Contains(@"\Documents\config.json", result);
        }

        [TestMethod]
        public void SanitizeSensitiveData_UnixHomePath_RedactsUsername()
        {
            var result = ExceptionExtensions.SanitizeSensitiveData(
                "File not found: /home/testuser/config.yml");
            Assert.DoesNotContain("testuser", result);
            // No colon or equals in the match, so the whole match becomes [REDACTED]
            Assert.Contains("[REDACTED]/config.yml", result);
        }

        [TestMethod]
        public void SanitizeSensitiveData_UnixUsersPath_RedactsUsername()
        {
            var result = ExceptionExtensions.SanitizeSensitiveData(
                "Error in /Users/testuser/.bashrc");
            Assert.DoesNotContain("testuser", result);
            // No colon or equals in the match, so the whole match becomes [REDACTED]
            Assert.Contains("[REDACTED]/.bashrc", result);
        }

        #endregion

        #region Combined Scenarios

        [TestMethod]
        public void SanitizeSensitiveData_MultiplePatternsInOneString_RedactsAll()
        {
            var testPath = Path.Combine(AppContext.BaseDirectory, "logs", "app.log");
            var input = "Connection failed: Data Source=myserver;User ID=admin;Password=s3cret " +
                        $"using token=ghp_1234567890abcdef at {testPath}";
            var result = ExceptionExtensions.SanitizeSensitiveData(input);

            Assert.DoesNotContain("myserver", result);
            Assert.DoesNotContain("admin", result);
            Assert.DoesNotContain("s3cret", result);
            Assert.DoesNotContain("ghp_1234567890abcdef", result);
            // Multiple redactions (connection string values, password, token)
            Assert.IsGreaterThanOrEqualTo(3, CountOccurrences(result, "[REDACTED]"));
        }

        [TestMethod]
        public void SanitizeSensitiveData_RealWorldExceptionMessage_RedactsSensitiveParts()
        {
            // Simulates a realistic exception message from a database connection failure
            var input = """
                Exception type: System.Data.SqlClient.SqlException
                Message: Cannot open database "MyAppDb" requested by the login. The login failed.
                Login failed for user 'sa'.
                ConnectionString: Data Source=prod-db.internal;Initial Catalog=MyAppDb;User ID=sa;Password=SuperSecret123!
                """;

            var result = ExceptionExtensions.SanitizeSensitiveData(input);

            Assert.DoesNotContain("SuperSecret123!", result);
            Assert.DoesNotContain("prod-db.internal", result);
            // "sa" in key=value positions (User ID=sa, Password=...) should be redacted
            Assert.Contains("[REDACTED]", result);
        }

        [TestMethod]
        public void SanitizeSensitiveData_StackOverflowException_HandlesLongMessage()
        {
            // Simulates a very long repetitive message that could stress the regex
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("Stack overflow in recursive method:");
            for (int i = 0; i < 500; i++)
            {
                sb.AppendLine($"  at MyApp.Services.NestedService.RecursiveCall({i})");
            }

            var sw = System.Diagnostics.Stopwatch.StartNew();
            var result = ExceptionExtensions.SanitizeSensitiveData(sb.ToString());
            sw.Stop();

            // Should complete well within the timeout
            Assert.IsLessThan(90, sw.ElapsedMilliseconds,
                $"Sanitization took {sw.ElapsedMilliseconds}ms — should be well under the 100ms timeout.");
            Assert.IsNotNull(result);
        }

        #endregion

        #region Helpers

        private static int CountOccurrences(string text, string substring)
        {
            int count = 0;
            int index = 0;
            while ((index = text.IndexOf(substring, index, StringComparison.Ordinal)) >= 0)
            {
                count++;
                index += substring.Length;
            }
            return count;
        }

        #endregion

        #endregion

        [TestMethod]
        public void ToMessage_AggregateException_ListsEachInnerException()
        {
            var aggregate = new AggregateException("outer", new InvalidOperationException("first"), new ArgumentException("second"));

            var message = aggregate.ToMessage(string.Empty, ExceptionExtensions.ExceptionVerbosityLevels.Standard, false);

            Assert.Contains("AggregateException with 2 inner exceptions:", message);
            Assert.Contains("--- Inner Exception 1 ---", message);
            Assert.Contains("Message: first", message);
            Assert.Contains("--- Inner Exception 2 ---", message);
            Assert.Contains("Message: second", message);
        }

        [TestMethod]
        public void ToMessage_ExceptionWithData_ListsDataEntries()
        {
            var exception = new InvalidOperationException("failed");
            exception.Data["Reference"] = "ORDER-42";

            var message = exception.ToMessage(string.Empty, ExceptionExtensions.ExceptionVerbosityLevels.Standard, false, false);

            Assert.Contains("Exception Data:", message);
            Assert.Contains("  Reference: ORDER-42", message);
        }

        [TestMethod]
        public void ToMessage_InnerExceptionWithDataAtFullVerbosity_ListsInnerData()
        {
            var inner = new ArgumentException("inner");
            inner.Data["Code"] = "E1";
            var outer = new InvalidOperationException("outer", inner);

            var message = outer.ToMessage(string.Empty, ExceptionExtensions.ExceptionVerbosityLevels.Full, false, false);

            Assert.Contains("Inner exception: System.ArgumentException", message);
            Assert.Contains("  Code: E1", message);
        }

        [TestMethod]
        public void ToMessage_InnerExceptionWithDataAtStandardVerbosity_OmitsInnerData()
        {
            var inner = new ArgumentException("inner");
            inner.Data["Code"] = "E1";
            var outer = new InvalidOperationException("outer", inner);

            var message = outer.ToMessage(string.Empty, ExceptionExtensions.ExceptionVerbosityLevels.Standard, false, false);

            Assert.Contains("Message: inner", message);
            Assert.DoesNotContain("  Code: E1", message);
        }

        [TestMethod]
        public void ToMessage_ExceptionDataWithSensitiveValue_RedactsValue()
        {
            var exception = new InvalidOperationException("failed");
            exception.Data["Connection"] = "password=MyP@ssw0rd!";

            var message = exception.ToMessage(string.Empty, ExceptionExtensions.ExceptionVerbosityLevels.Standard, false);

            Assert.DoesNotContain("MyP@ssw0rd!", message);
            Assert.Contains("[REDACTED]", message);
        }
    }
}
