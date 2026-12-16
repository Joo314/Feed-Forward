using CloudinaryDotNet;
using CloudinaryDotNet.Actions;

namespace FeedForward.DAL.External.Storage;

public class CloudinaryStorage : IFileStorage
{
    private const string PrivateType = "private";

    private readonly CloudinarySettings _settings;
    private readonly Lazy<Cloudinary> _cloudinary;

    public CloudinaryStorage(CloudinarySettings settings)
    {
        _settings = settings;
        _cloudinary = new Lazy<Cloudinary>(() =>
            new Cloudinary(new Account(settings.CloudName, settings.ApiKey, settings.ApiSecret)) { Api = { Secure = true } });
    }

    public bool IsConfigured => _settings.IsConfigured;

    public Task<StoredFile> UploadPublicImageAsync(Stream content, string fileName, string folder, CancellationToken cancellationToken = default) =>
        UploadAsync(content, fileName, folder, isPrivate: false, cancellationToken);

    public Task<StoredFile> UploadPrivateImageAsync(Stream content, string fileName, string folder, CancellationToken cancellationToken = default) =>
        UploadAsync(content, fileName, folder, isPrivate: true, cancellationToken);

    public string GetTemporaryUrl(string publicId, TimeSpan lifetime) =>
        _cloudinary.Value.DownloadPrivate(publicId, attachment: false, format: "jpg", type: PrivateType,
            expiresAt: DateTimeOffset.UtcNow.Add(lifetime).ToUnixTimeSeconds());

    public async Task DeleteAsync(string publicId, bool isPrivate) =>
        await _cloudinary.Value.DestroyAsync(new DeletionParams(publicId) { Type = isPrivate ? PrivateType : "upload" });

    private async Task<StoredFile> UploadAsync(Stream content, string fileName, string folder, bool isPrivate, CancellationToken cancellationToken)
    {
        var uploadParams = new ImageUploadParams
        {
            File = new FileDescription(fileName, content),
            Folder = $"{_settings.RootFolder}/{folder}",
            UseFilename = false,
            UniqueFilename = true,
            Overwrite = false,
            // Re-encoding to JPEG drops EXIF / GPS metadata from the stored image.
            Format = "jpg",
            Type = isPrivate ? PrivateType : "upload"
        };

        var result = await _cloudinary.Value.UploadAsync(uploadParams, cancellationToken);
        if (result.Error != null && result.Error.Message.Contains("Invalid image file", StringComparison.OrdinalIgnoreCase))
            throw new InvalidImageException(result.Error.Message);
        if (result.Error != null)
            throw new InvalidOperationException($"Cloudinary upload failed: {result.Error.Message}");

        return new StoredFile(result.SecureUrl.ToString(), result.PublicId);
    }
}
