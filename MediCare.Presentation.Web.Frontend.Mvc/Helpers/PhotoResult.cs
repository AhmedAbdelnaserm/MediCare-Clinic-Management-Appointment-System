using MediCare.Common.Interface;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.Presentation.Web.Frontend.Mvc.Helpers;

/// <summary>Streams a stored doctor photo with a content type taken from its stored extension.</summary>
public static class PhotoResult
{
    public static IActionResult From(Controller controller, IFileStorageService storage, string key)
    {
        var contentType = Path.GetExtension(key).ToLowerInvariant() switch
        {
            ".jpg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => null
        };

        if (contentType == null || !storage.Exists(key))
            return controller.NotFound();

        controller.Response.Headers["X-Content-Type-Options"] = "nosniff";
        controller.Response.Headers["Cache-Control"] = "private, max-age=300";

        return controller.File(storage.OpenRead(key), contentType);
    }
}
