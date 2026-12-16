using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using unplayd.Users;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace unplayd.Controllers;

public sealed record RegisterRequest(string? Username, string? Password);

public sealed record LoginRequest(string? Username, string? Password);

[ApiController]
[Route("api/users")]
public class UsersController(UserRepository users, IconStorage icons) : ControllerBase
{
    private const int MaxUsernameLength = 32; // user_account.username is varchar(32)
    private const int MinPasswordLength = 8;
    private const int MaxPasswordBytes = 72;  // bcrypt ignores everything after 72 bytes
    private const int BcryptWorkFactor = 12;

    // Checked when the username does not exist, so a missing user takes as long
    // as a wrong password and the response time does not reveal which names exist.
    private static readonly string DummyHash = BCrypt.Net.BCrypt.HashPassword("not-a-real-password", BcryptWorkFactor);

    /// <summary>Creates an account. The password is stored as a salted bcrypt hash.</summary>
    [EnableRateLimiting(RateLimits.Register)]
    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request, CancellationToken ct)
    {
        var username = request.Username?.Trim();
        var password = request.Password;

        if (string.IsNullOrEmpty(username) || username.Length > MaxUsernameLength)
            return BadRequest($"Username must be 1 to {MaxUsernameLength} characters.");
        if (string.IsNullOrEmpty(password) || password.Length < MinPasswordLength)
            return BadRequest($"Password must be at least {MinPasswordLength} characters.");
        if (Encoding.UTF8.GetByteCount(password) > MaxPasswordBytes)
            return BadRequest($"Password must be at most {MaxPasswordBytes} bytes.");

        // BCrypt makes a random salt for every hash and stores it in the result.
        var hash = BCrypt.Net.BCrypt.HashPassword(password, BcryptWorkFactor);

        var id = await users.CreateAsync(username, hash, ct);
        if (id is null)
            return Conflict("That username is taken.");

        return StatusCode(StatusCodes.Status201Created, new { id, username });
    }

    /// <summary>Checks the password and, if it is right, starts a session (cookie).</summary>
    [EnableRateLimiting(RateLimits.Login)]
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var username = request.Username?.Trim();
        var password = request.Password;
        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            return BadRequest("Username and password are required.");

        var user = await users.FindByUsernameAsync(username, ct);
        // Same work and same answer for "no such user" and "wrong password".
        var valid = BCrypt.Net.BCrypt.Verify(password, user?.PasswordHash ?? DummyHash)
                    && user is not null
                    && Encoding.UTF8.GetByteCount(password) <= MaxPasswordBytes;
        if (!valid)
            return Unauthorized("Invalid username or password.");

        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, user!.Value.Id.ToString()), new Claim(ClaimTypes.Name, user.Value.Username)],
            CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));

        // Report the stored spelling, not the case the user typed.
        return Ok(new { id = user.Value.Id, username = user.Value.Username });
    }

    /// <summary>Ends the session.</summary>
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }

    /// <summary>
    /// Sets or replaces the signed-in user's profile picture. Multipart form
    /// with one file field named <c>file</c>: PNG, JPEG or WebP, at most 2 MB.
    /// The type is read from the file's first bytes, not from its name or
    /// Content-Type. The old picture's file and row are removed.
    /// </summary>
    [Authorize]
    [EnableRateLimiting(RateLimits.IconUpload)]
    [RequestSizeLimit(IconStorage.MaxBytes + 64 * 1024)] // the file plus form overhead; larger is 413
    [Consumes("multipart/form-data")]
    [DisableFormBinding]
    [HttpPut("me/icon")]
    public async Task<IActionResult> SetIcon(CancellationToken ct)
    {
        // The form is read here (not bound) so an oversized body can be answered with 413.
        IFormFile? file;
        try
        {
            file = (await Request.ReadFormAsync(ct)).Files["file"];
        }
        catch (Exception e) when (e is BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge }
                                  or InvalidDataException { InnerException: BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge } })
        {
            return StatusCode(StatusCodes.Status413PayloadTooLarge, "The picture must be at most 2 MB.");
        }
        catch (InvalidDataException)
        {
            return BadRequest("The form could not be read.");
        }

        if (file is null || file.Length == 0)
            return BadRequest("Send the picture as a form file field named \"file\".");
        if (file.Length > IconStorage.MaxBytes)
            return StatusCode(StatusCodes.Status413PayloadTooLarge, "The picture must be at most 2 MB.");

        string? extension;
        await using (var content = file.OpenReadStream())
        {
            var head = new byte[12];
            var read = await content.ReadAtLeastAsync(head, head.Length, throwOnEndOfStream: false, ct);
            extension = IconStorage.DetectExtension(head.AsSpan(0, read));
        }
        if (extension is null)
            return StatusCode(StatusCodes.Status415UnsupportedMediaType, "The picture must be a PNG, JPEG or WebP file.");

        string url;
        await using (var content = file.OpenReadStream())
            url = await icons.SaveAsync(content, extension, ct);

        (bool Found, string? OldUrl) result;
        try
        {
            result = await users.ReplaceIconAsync(int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), url, ct);
        }
        catch
        {
            icons.Delete(url); // nothing points at the new file
            throw;
        }

        if (!result.Found)
        {
            icons.Delete(url);
            return Unauthorized("The account no longer exists.");
        }
        icons.Delete(result.OldUrl);
        return Ok(new { url });
    }

    /// <summary>
    /// Public profile of any user: basic info, profile picture and a page of
    /// their reviews (newest first). Public. No password or other private data.
    /// </summary>
    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(
        int id, [FromQuery] int limit = 20, [FromQuery] int offset = 0, CancellationToken ct = default)
    {
        if (id <= 0)
            return BadRequest("User ids are positive.");
        if (limit is < 1 or > 100)
            return BadRequest("limit must be 1 to 100.");
        if (offset < 0)
            return BadRequest("offset must not be negative.");

        var profile = await users.GetProfileAsync(id, ct);
        if (profile is null)
            return NotFound("There is no such user.");

        var reviews = await users.GetReviewsAsync(id, limit, offset, ct);
        return Ok(new
        {
            profile.Id,
            profile.Username,
            profile.CreatedAt,
            profile.UpdatedAt,
            icon = profile.Icon,
            reviews = new { total = reviews.Total, limit, offset, items = reviews.Items },
        });
    }

    /// <summary>The signed-in user; 401 without a valid session.</summary>
    [Authorize]
    [HttpGet("me")]
    public IActionResult Me() => Ok(new
    {
        id = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!),
        username = User.Identity!.Name,
    });
}
