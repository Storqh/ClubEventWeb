using System.ComponentModel.DataAnnotations;

namespace ClubEventWeb.Models;

public sealed class CommunityBoardViewModel
{
    public IReadOnlyList<ClubPost> Posts { get; init; } = [];
    public IReadOnlyDictionary<string, CommunityAuthorViewModel> Authors { get; init; } = new Dictionary<string, CommunityAuthorViewModel>();
    public IReadOnlyList<ProfileCardViewModel> Members { get; init; } = [];
    public CreateClubPostViewModel NewPost { get; init; } = new();
    public int CurrentPage { get; init; } = 1;
    public int TotalPages { get; init; } = 1;
    public int TotalPosts { get; init; }
}

public sealed class CommunityAuthorViewModel
{
    public string UserId { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string? AvatarUrl { get; init; }
}

public sealed class CreateClubPostViewModel
{
    [Required, StringLength(160)]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(10000)]
    public string Content { get; set; } = string.Empty;
}

public sealed class CreateClubPostCommentViewModel
{
    [Required, StringLength(3000)]
    public string Content { get; set; } = string.Empty;
}

public sealed class EditClubPostViewModel
{
    public int Id { get; set; }
    public int ReturnPage { get; set; } = 1;

    [Required, StringLength(160)]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(10000)]
    public string Content { get; set; } = string.Empty;
}
