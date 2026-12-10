namespace FeedForward.BLL.DTOs.Common;

// An uploaded file, read from the multipart form by the controller (the BLL never sees IFormFile).
public record FileUpload(Stream Content, string FileName, long Length);
