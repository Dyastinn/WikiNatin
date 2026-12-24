using System.ComponentModel.DataAnnotations;
using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Web.Features.Comments;

// Error messages are names in CommentsText.resx.
public class CommentForm
{
    [Required(ErrorMessage = "Comments.TextRequired")]
    [StringLength(2000, ErrorMessage = "Comments.TextTooLong")]
    [NoNullCharacter(ErrorMessage = "App.TextNotAllowed")]
    public string? Text { get; set; }
}
