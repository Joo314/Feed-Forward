namespace FeedForward.DAL.External.Storage;

// Image storage. Meal images are public; handover photos are private and shown only through a temporary URL (BR-14).
public interface IFileStorage
{
    bool IsConfigured { get; }

    Task<StoredFile> UploadPublicImageAsync(Stream content, string fileName, string folder, CancellationToken cancellationToken = default);

    // Private upload; GPS / EXIF data is removed (the image is re-encoded as JPEG).
    Task<StoredFile> UploadPrivateImageAsync(Stream content, string fileName, string folder, CancellationToken cancellationToken = default);

    string GetTemporaryUrl(string publicId, TimeSpan lifetime);

    Task DeleteAsync(string publicId, bool isPrivate);
}
