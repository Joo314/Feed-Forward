using FeedForward.BLL.DTOs.Common;
using FeedForward.BLL.Errors;

namespace FeedForward.BLL.Helpers;

// JPEG / PNG only, checked by the file's first bytes (the name and content type can lie).
public static class ImageFileRules
{
    private static readonly byte[] Jpeg = { 0xFF, 0xD8, 0xFF };
    private static readonly byte[] Png = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

    // Returns an error code, or null when the file is fine. Leaves the stream at position 0.
    public static string? Check(FileUpload? file, long maxBytes)
    {
        if (file == null || file.Length == 0)
            return ErrorCodes.FileRequired;
        if (file.Length > maxBytes)
            return ErrorCodes.FileTooLarge;

        var header = new byte[8];
        var read = 0;
        while (read < header.Length)
        {
            var n = file.Content.Read(header, read, header.Length - read);
            if (n == 0)
                break;
            read += n;
        }
        if (file.Content.CanSeek)
            file.Content.Position = 0;

        var span = header.AsSpan(0, read);
        return span.StartsWith(Jpeg) || span.StartsWith(Png) ? null : ErrorCodes.FileTypeNotAllowed;
    }
}
