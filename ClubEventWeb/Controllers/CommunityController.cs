using System.Security.Claims;
using ClubEventWeb.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

public sealed class CommunityController : Controller
{
    private const string ContributorRoles = AppRoles.Admin + "," + AppRoles.CheckIn + "," + AppRoles.Student;
    private const int PostsPerPage = 10;
    private readonly ClubEventDbContext _context;
    private readonly AuthDbContext _authContext;
    private readonly UserManager<IdentityUser> _userManager;

    public CommunityController(ClubEventDbContext context, AuthDbContext authContext, UserManager<IdentityUser> userManager)
    {
        _context = context;
        _authContext = authContext;
        _userManager = userManager;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int page = 1)
    {
        return View(await LoadBoardAsync(page));
    }

    [Authorize(Roles = ContributorRoles)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind(Prefix = "NewPost")] CreateClubPostViewModel model, int page = 1)
    {
        if (!ModelState.IsValid)
        {
            return View("Index", await LoadBoardAsync(page, model));
        }

        model.Title = model.Title.Trim();
        model.Content = model.Content.Trim();
        if (string.IsNullOrWhiteSpace(model.Title) || string.IsNullOrWhiteSpace(model.Content))
        {
            ModelState.AddModelError(string.Empty, "Tiêu đề và nội dung không được để trống. / Title and content cannot be blank.");
            return View("Index", await LoadBoardAsync(page, model));
        }

        var post = new ClubPost
        {
            Title = model.Title,
            Content = model.Content,
            AuthorUserId = CurrentUserId(),
            AuthorDisplayName = CurrentDisplayName(),
            CreatedAt = DateTime.UtcNow
        };
        _context.ClubPosts.Add(post);
        await _context.SaveChangesAsync();
        SetCommunitySuccess("Đã đăng bài viết.", "Your post was published.");
        return RedirectToAction(nameof(Index), new { page = 1 });
    }

    [Authorize(Roles = ContributorRoles)]
    [HttpGet]
    public async Task<IActionResult> Edit(int id, int page = 1)
    {
        var post = await _context.ClubPosts.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id);
        if (post == null)
        {
            return NotFound();
        }
        if (!CanManage(post.AuthorUserId))
        {
            return Forbid();
        }

        return View(new EditClubPostViewModel { Id = post.Id, Title = post.Title, Content = post.Content, ReturnPage = Math.Max(1, page) });
    }

    [Authorize(Roles = ContributorRoles)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(EditClubPostViewModel model)
    {
        var post = await _context.ClubPosts.FirstOrDefaultAsync(item => item.Id == model.Id);
        if (post == null)
        {
            return NotFound();
        }
        if (!CanManage(post.AuthorUserId))
        {
            return Forbid();
        }
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        model.Title = model.Title.Trim();
        model.Content = model.Content.Trim();
        if (string.IsNullOrWhiteSpace(model.Title) || string.IsNullOrWhiteSpace(model.Content))
        {
            ModelState.AddModelError(string.Empty, "Tiêu đề và nội dung không được để trống. / Title and content cannot be blank.");
            return View(model);
        }

        post.Title = model.Title;
        post.Content = model.Content;
        post.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        SetCommunitySuccess("Đã cập nhật bài viết.", "Your post was updated.");
        return RedirectToAction(nameof(Index), new { page = Math.Max(1, model.ReturnPage) });
    }

    [Authorize(Roles = ContributorRoles)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, int page = 1)
    {
        var post = await _context.ClubPosts.FirstOrDefaultAsync(item => item.Id == id);
        if (post == null)
        {
            return NotFound();
        }
        if (!CanManage(post.AuthorUserId))
        {
            return Forbid();
        }

        _context.ClubPosts.Remove(post);
        await _context.SaveChangesAsync();
        SetCommunitySuccess("Đã xóa bài viết.", "Your post was deleted.");
        return RedirectToAction(nameof(Index), new { page = Math.Max(1, page) });
    }

    [Authorize(Roles = ContributorRoles)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateComment(int postId, CreateClubPostCommentViewModel model, int page = 1)
    {
        var postExists = await _context.ClubPosts.AnyAsync(item => item.Id == postId);
        if (!postExists)
        {
            return NotFound();
        }
        if (!ModelState.IsValid)
        {
            SetCommunityError("Bình luận không được để trống và tối đa 3000 ký tự.", "Comments must not be empty and must be 3000 characters or fewer.");
            return RedirectToAction(nameof(Index), new { page = Math.Max(1, page) });
        }

        _context.ClubPostComments.Add(new ClubPostComment
        {
            PostId = postId,
            Content = model.Content.Trim(),
            AuthorUserId = CurrentUserId(),
            AuthorDisplayName = CurrentDisplayName(),
            CreatedAt = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();
        SetCommunitySuccess("Đã thêm bình luận.", "Your comment was added.");
        return RedirectToAction(nameof(Index), new { page = Math.Max(1, page) });
    }

    [Authorize(Roles = ContributorRoles)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditComment(int id, string content, int page = 1)
    {
        var comment = await _context.ClubPostComments.FirstOrDefaultAsync(item => item.Id == id);
        if (comment == null)
        {
            return NotFound();
        }
        if (!CanManage(comment.AuthorUserId))
        {
            return Forbid();
        }

        var trimmedContent = content?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedContent) || trimmedContent.Length > 3000)
        {
            SetCommunityError("Bình luận không được để trống và tối đa 3000 ký tự.", "Comments must not be empty and must be 3000 characters or fewer.");
            return RedirectToAction(nameof(Index), new { page = Math.Max(1, page) });
        }

        comment.Content = trimmedContent;
        comment.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        SetCommunitySuccess("Đã cập nhật bình luận.", "Your comment was updated.");
        return RedirectToAction(nameof(Index), new { page = Math.Max(1, page) });
    }

    [Authorize(Roles = ContributorRoles)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteComment(int id, int page = 1)
    {
        var comment = await _context.ClubPostComments.FirstOrDefaultAsync(item => item.Id == id);
        if (comment == null)
        {
            return NotFound();
        }
        if (!CanManage(comment.AuthorUserId))
        {
            return Forbid();
        }

        _context.ClubPostComments.Remove(comment);
        await _context.SaveChangesAsync();
        SetCommunitySuccess("Đã xóa bình luận.", "Your comment was deleted.");
        return RedirectToAction(nameof(Index), new { page = Math.Max(1, page) });
    }

    private async Task<CommunityBoardViewModel> LoadBoardAsync(int requestedPage, CreateClubPostViewModel? newPost = null)
    {
        var totalPosts = await _context.ClubPosts.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalPosts / (double)PostsPerPage));
        var page = Math.Clamp(requestedPage, 1, totalPages);
        var posts = await _context.ClubPosts.AsNoTracking()
            .Include(post => post.Comments.OrderBy(comment => comment.CreatedAt))
            .OrderByDescending(post => post.CreatedAt)
            .ThenByDescending(post => post.Id)
            .Skip((page - 1) * PostsPerPage)
            .Take(PostsPerPage)
            .ToListAsync();

        return new CommunityBoardViewModel
        {
            Posts = posts,
            Authors = await LoadAuthorsAsync(posts),
            Members = await LoadCommunityMembersAsync(),
            NewPost = newPost ?? new CreateClubPostViewModel(),
            CurrentPage = page,
            TotalPages = totalPages,
            TotalPosts = totalPosts
        };
    }

    private async Task<List<ProfileCardViewModel>> LoadCommunityMembersAsync()
    {
        var roleAssignments = await (from userRole in _authContext.UserRoles.AsNoTracking()
                                     join role in _authContext.Roles.AsNoTracking() on userRole.RoleId equals role.Id
                                     where role.Name == AppRoles.Admin || role.Name == AppRoles.CheckIn || role.Name == AppRoles.Student
                                     select new { userRole.UserId, role.Name })
            .ToListAsync();
        var rolesByUser = roleAssignments.GroupBy(assignment => assignment.UserId)
            .ToDictionary(group => group.Key, group => group.Select(assignment => assignment.Name).ToHashSet(StringComparer.Ordinal));
        var members = new List<ProfileCardViewModel>(rolesByUser.Count);
        foreach (var userIdBatch in rolesByUser.Keys.Chunk(1000))
        {
            var users = await _authContext.Users.AsNoTracking()
                .Where(user => userIdBatch.Contains(user.Id))
                .OrderBy(user => user.Email)
                .ToListAsync();
            var claims = await _authContext.UserClaims.AsNoTracking()
                .Where(claim => userIdBatch.Contains(claim.UserId)
                    && (claim.ClaimType == ProfileClaims.DisplayName || claim.ClaimType == ProfileClaims.Bio || claim.ClaimType == ProfileClaims.Avatar))
                .ToListAsync();
            var claimsByUser = claims.GroupBy(claim => claim.UserId)
                .ToDictionary(group => group.Key, group => group.ToDictionary(claim => claim.ClaimType!, claim => claim.ClaimValue));

            foreach (var user in users)
            {
                var roles = rolesByUser[user.Id];
                var profileClaims = claimsByUser.GetValueOrDefault(user.Id);
                members.Add(new ProfileCardViewModel
                {
                    UserId = user.Id,
                    DisplayName = profileClaims?.GetValueOrDefault(ProfileClaims.DisplayName) ?? "Chưa cập nhật tên",
                    Role = roles.Contains(AppRoles.Admin) ? AppRoles.Admin
                        : roles.Contains(AppRoles.CheckIn) ? AppRoles.CheckIn
                        : AppRoles.Student,
                    Bio = profileClaims?.GetValueOrDefault(ProfileClaims.Bio),
                    AvatarUrl = profileClaims?.GetValueOrDefault(ProfileClaims.Avatar),
                    CanEdit = User.IsInRole(AppRoles.Admin)
                        || string.Equals(user.Id, User.FindFirstValue(ClaimTypes.NameIdentifier), StringComparison.Ordinal)
                });
            }
        }

        return members;
    }

    private async Task<IReadOnlyDictionary<string, CommunityAuthorViewModel>> LoadAuthorsAsync(IReadOnlyCollection<ClubPost> posts)
    {
        var userIds = posts.SelectMany(post => post.Comments.Select(comment => comment.AuthorUserId).Append(post.AuthorUserId))
            .Where(userId => !string.IsNullOrWhiteSpace(userId))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (userIds.Length == 0)
        {
            return new Dictionary<string, CommunityAuthorViewModel>();
        }

        var users = new Dictionary<string, IdentityUser>(StringComparer.Ordinal);
        var claims = new List<IdentityUserClaim<string>>();
        foreach (var userIdBatch in userIds.Chunk(1000))
        {
            var batchUsers = await _authContext.Users.AsNoTracking()
                .Where(user => userIdBatch.Contains(user.Id))
                .ToListAsync();
            foreach (var user in batchUsers)
            {
                users.Add(user.Id, user);
            }

            claims.AddRange(await _authContext.UserClaims.AsNoTracking()
                .Where(claim => userIdBatch.Contains(claim.UserId)
                    && (claim.ClaimType == ProfileClaims.DisplayName || claim.ClaimType == ProfileClaims.Avatar))
                .ToListAsync());
        }

        var claimsByUser = claims.GroupBy(claim => claim.UserId)
            .ToDictionary(group => group.Key, group => group.ToDictionary(claim => claim.ClaimType!, claim => claim.ClaimValue));

        return users.Values.ToDictionary(user => user.Id, user =>
        {
            var profileClaims = claimsByUser.GetValueOrDefault(user.Id);
            return new CommunityAuthorViewModel
            {
                UserId = user.Id,
                DisplayName = profileClaims?.GetValueOrDefault(ProfileClaims.DisplayName) ?? "Chưa cập nhật tên",
                AvatarUrl = profileClaims?.GetValueOrDefault(ProfileClaims.Avatar)
            };
        });
    }

    private void SetCommunitySuccess(string messageVi, string messageEn)
    {
        TempData["CommunitySuccessVi"] = messageVi;
        TempData["CommunitySuccessEn"] = messageEn;
    }

    private void SetCommunityError(string messageVi, string messageEn)
    {
        TempData["CommunityErrorVi"] = messageVi;
        TempData["CommunityErrorEn"] = messageEn;
    }

    private string CurrentUserId() => User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException("Authenticated user identifier claim is missing.");

    private string CurrentDisplayName()
    {
        if (User.IsInRole(AppRoles.Admin))
        {
            return AppRoles.Admin;
        }
        if (User.IsInRole(AppRoles.CheckIn))
        {
            return AppRoles.CheckIn;
        }
        return AppRoles.Student;
    }

    private bool CanManage(string authorUserId) => User.IsInRole(AppRoles.Admin)
        || string.Equals(User.FindFirstValue(ClaimTypes.NameIdentifier), authorUserId, StringComparison.Ordinal);
}
