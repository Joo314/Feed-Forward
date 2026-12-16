namespace FeedForward.DAL.External.Storage;

// The storage service is working but could not read the file as an image (damaged or cut off).
public class InvalidImageException : Exception
{
    public InvalidImageException(string message) : base(message)
    {
    }
}
