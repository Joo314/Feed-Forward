namespace FeedForward.DAL.Entities;

/// <summary>Approved questions and answers; the chatbot answers general questions only from here. Table: FaqEntries.</summary>
public class FaqEntry
{
    public int Id { get; set; }
    public string QuestionAr { get; set; } = string.Empty;
    public string AnswerAr { get; set; } = string.Empty;
    public string QuestionEn { get; set; } = string.Empty;
    public string AnswerEn { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public int UpdatedByAdminId { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    // Navigation properties
    public User UpdatedByAdmin { get; set; } = null!;
}
