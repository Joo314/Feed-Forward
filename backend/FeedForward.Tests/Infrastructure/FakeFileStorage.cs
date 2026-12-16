using FeedForward.DAL.External.Storage;

namespace FeedForward.Tests.Infrastructure;

// Test double of Cloudinary.
public class FakeFileStorage : IFileStorage
{
    private int _counter;

    public bool IsConfigured { get; set; } = true;
    public bool RejectsImages { get; set; }
    public List<string> PrivateUploads { get; } = new();

    public Task<StoredFile> UploadPublicImageAsync(Stream content, string fileName, string folder, CancellationToken cancellationToken = default)
    {
        if (RejectsImages)
            throw new InvalidImageException("Invalid image file");
        var id = $"{folder}/pub-{Interlocked.Increment(ref _counter)}";
        return Task.FromResult(new StoredFile($"https://img.test/{id}.jpg", id));
    }

    public Task<StoredFile> UploadPrivateImageAsync(Stream content, string fileName, string folder, CancellationToken cancellationToken = default)
    {
        if (RejectsImages)
            throw new InvalidImageException("Invalid image file");
        var id = $"{folder}/priv-{Interlocked.Increment(ref _counter)}";
        PrivateUploads.Add(id);
        return Task.FromResult(new StoredFile($"https://img.test/private/{id}.jpg", id));
    }

    public string GetTemporaryUrl(string publicId, TimeSpan lifetime) => $"https://img.test/signed/{publicId}?ttl={(int)lifetime.TotalSeconds}";

    public Task DeleteAsync(string publicId, bool isPrivate) => Task.CompletedTask;

    public static FeedForward.BLL.DTOs.Common.FileUpload Jpeg() =>
        new(new MemoryStream(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, 0x4A, 0x46, 0x49, 0x46 }), "photo.jpg", 10);

    public static FeedForward.BLL.DTOs.Common.FileUpload NotAnImage() =>
        new(new MemoryStream("hello world"u8.ToArray()), "photo.jpg", 11);
}
