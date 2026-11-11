using System.ComponentModel.DataAnnotations;

namespace ClubEventWeb.Models;

public sealed class ClubPostComment
{
    public int Id { get; set; }

    public int PostId { get; set; }

    [Required, StringLength(3000)]
    public string Content { get; set; } = string.Empty;

    [Required, StringLength(450)]
    public string AuthorUserId { get; set; } = string.Empty;

    [Required, StringLength(256)]
    public string AuthorDisplayName { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public ClubPost Post { get; set; } = null!;
}
