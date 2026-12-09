namespace FeedForward.BLL.DTOs.Settings;

// FR-05: meal image JPEG/PNG <= 5 MB (CLASSES_SPECS Meal).
public class MealSettings
{
    public long MaxImageBytes { get; set; } = 5 * 1024 * 1024;
}
