using System.ComponentModel.DataAnnotations;

namespace HypnoTech.Cms.Areas.Settings.ViewModels;

public sealed class MailingListUpdate
{
    [Required, StringLength(180)]
    [RegularExpression(@"[^\r\n]+", ErrorMessage = "Use a single line for the subject.")]
    public string Subject { get; set; }

    [Required, StringLength(20000)]
    public string Message { get; set; }
}
