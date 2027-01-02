using System.Text.Encodings.Web;
using System.Text.Json;

namespace PrReviewAgent.Common;

static class Json
{
    public static readonly JsonSerializerOptions Readable = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping   // кириллица без \uXXXX
    };
}
