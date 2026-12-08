using System.Collections.Specialized;
using System.Text;
using System.Web;


namespace ISynergy.Framework.Core.Extensions;

public static class UriExtensions
{
    public static Uri AddQueryParameter(this Uri uri, string name, string value)
    {
        var httpValueCollection = HttpUtility.ParseQueryString(uri.Query);

        if (httpValueCollection.AllKeys.Contains(name))
            httpValueCollection.Remove(name);

        httpValueCollection.Add(name, value);

        var uriBuilder = new UriBuilder(uri);

        uriBuilder.Query = httpValueCollection.Count == 0
            ? string.Empty
            : BuildQueryString(httpValueCollection);

        return uriBuilder.Uri;
    }

    /// <summary>
    /// Builds the URL-encoded query string of a collection, with the values of each key joined by '&amp;'.
    /// </summary>
    private static string BuildQueryString(NameValueCollection httpValueCollection)
    {
        var sb = new StringBuilder();

        for (int i = 0; i < httpValueCollection.Count; i++)
        {
            var encodedKey = HttpUtility.UrlEncode(httpValueCollection.GetKey(i));
            var values = httpValueCollection.GetValues(i);

            if (values is null || values.Length == 0)
            {
                AppendParameter(sb, encodedKey, string.Empty);
                continue;
            }

            // Every value is its own parameter, so a repeated key keeps all of its values.
            foreach (var value in values)
                AppendParameter(sb, encodedKey, HttpUtility.UrlEncode(value));
        }

        return sb.ToString();
    }

    private static void AppendParameter(StringBuilder sb, string? encodedKey, string? encodedValue)
    {
        if (sb.Length > 0)
            sb.Append('&');

        if (encodedKey is not null)
            sb.Append(encodedKey).Append('=');

        sb.Append(encodedValue);
    }
}
