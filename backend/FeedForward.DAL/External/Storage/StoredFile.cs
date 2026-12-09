namespace FeedForward.DAL.External.Storage;

// Url: public URL (meal images) or the private storage URL (handover photos, never shown directly).
public record StoredFile(string Url, string PublicId);
