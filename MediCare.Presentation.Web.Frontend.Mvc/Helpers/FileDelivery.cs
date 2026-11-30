using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace MediCare.Presentation.Web.Frontend.Mvc.Helpers;

/// <summary>Sends stored record files either as a download or inline in the browser.</summary>
public static class FileDelivery
{
    private static readonly HashSet<string> Viewable = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".jpg", ".jpeg", ".png", ".webp", ".txt"
    };

    public static bool IsViewable(string? fileName) =>
        !string.IsNullOrWhiteSpace(fileName) && Viewable.Contains(Path.GetExtension(fileName));

    public static IActionResult Send(Controller controller, Stream stream, string contentType, string fileName, bool inline)
    {
        controller.Response.Headers["X-Content-Type-Options"] = "nosniff";
        controller.Response.Headers["Cache-Control"] = "private, no-store";

        if (inline && IsViewable(fileName))
        {
            var disposition = new ContentDispositionHeaderValue("inline");
            disposition.SetHttpFileName(fileName);
            controller.Response.Headers[HeaderNames.ContentDisposition] = disposition.ToString();

            return controller.File(stream, contentType);
        }

        return controller.File(stream, contentType, fileName);
    }
}
