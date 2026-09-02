using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using SaaSForge.Application.Features.Auth.Commands;
using SaaSForge.Application.Features.Users.DTOs;
using SaaSForge.Application.Features.Users.Queries;
using SaaSForge.Infrastructure.Email;
using SaaSForge.Shared.Models;
using Xunit;

namespace SaaSForge.Tests;

public class ResultSerializationTests
{
    private static readonly JsonSerializerOptions CacheOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    [Fact]
    public void A_successful_result_survives_a_json_round_trip()
    {
        var original = Result<PagedResult<UserDto>>.Success(new PagedResult<UserDto>
        {
            Items = [new UserDto { Email = "a@acme.test", FirstName = "A", LastName = "One" }],
            TotalCount = 1,
            PageNumber = 1,
            PageSize = 10
        });

        var json = JsonSerializer.Serialize(original, CacheOptions);
        var restored = JsonSerializer.Deserialize<Result<PagedResult<UserDto>>>(json, CacheOptions);

        // Private setters are skipped by System.Text.Json unless opted in, so a cached result
        // used to come back as a failure with a null payload.
        Assert.NotNull(restored);
        Assert.True(restored!.IsSuccess);
        Assert.Equal(200, restored.StatusCode);
        Assert.Equal(1, restored.Data!.TotalCount);
        Assert.Equal("a@acme.test", restored.Data.Items[0].Email);
    }

    [Fact]
    public void A_failed_result_survives_a_json_round_trip()
    {
        var json = JsonSerializer.Serialize(Result.Failure("Nope.", 404), CacheOptions);
        var restored = JsonSerializer.Deserialize<Result>(json, CacheOptions);

        Assert.NotNull(restored);
        Assert.False(restored!.IsSuccess);
        Assert.Equal(404, restored.StatusCode);
        Assert.Equal("Nope.", restored.Error);
        Assert.Equal(["Nope."], restored.Errors);
    }
}

public class PagedResultTests
{
    [Theory]
    [InlineData(0, 10, 0)]
    [InlineData(1, 10, 1)]
    [InlineData(10, 10, 1)]
    [InlineData(11, 10, 2)]
    [InlineData(95, 10, 10)]
    public void TotalPages_rounds_up(int totalCount, int pageSize, int expected)
    {
        var page = new PagedResult<string> { TotalCount = totalCount, PageSize = pageSize, PageNumber = 1 };
        Assert.Equal(expected, page.TotalPages);
    }

    [Fact]
    public void TotalPages_does_not_divide_by_zero()
    {
        var page = new PagedResult<string> { TotalCount = 5, PageSize = 0, PageNumber = 1 };
        Assert.Equal(0, page.TotalPages);
        Assert.False(page.HasNext);
    }

    [Fact]
    public void Navigation_flags_reflect_the_current_page()
    {
        var middle = new PagedResult<string> { TotalCount = 30, PageSize = 10, PageNumber = 2 };
        Assert.True(middle.HasPrevious);
        Assert.True(middle.HasNext);

        var last = new PagedResult<string> { TotalCount = 30, PageSize = 10, PageNumber = 3 };
        Assert.True(last.HasPrevious);
        Assert.False(last.HasNext);
    }
}

public class QueryValidationTests
{
    [Theory]
    [InlineData(0, 10)]
    [InlineData(-1, 10)]
    [InlineData(1, 0)]
    [InlineData(1, 1000)]
    public void Paging_outside_the_supported_range_is_rejected(int pageNumber, int pageSize)
    {
        // Page 0 produced a negative SQL OFFSET, which SQL Server rejects with a 500.
        var result = new GetUsersQueryValidator().Validate(new GetUsersQuery(pageNumber, pageSize));
        Assert.False(result.IsValid);
    }

    [Fact]
    public void Sensible_paging_is_accepted()
    {
        Assert.True(new GetUsersQueryValidator().Validate(new GetUsersQuery(1, 10)).IsValid);
        Assert.True(new GetUsersQueryValidator().Validate(new GetUsersQuery(5, 100, "smith")).IsValid);
    }

    [Fact]
    public void Login_does_not_impose_a_password_policy_on_existing_credentials()
    {
        // Rejecting a short password here would answer 422 instead of 401 and leak the policy.
        var result = new LoginCommandValidator().Validate(
            new LoginCommand("user@acme.test", "short", "1.1.1.1"));

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("nope")]
    [InlineData("")]
    public void Login_still_requires_a_well_formed_email_and_a_password(string email)
    {
        var result = new LoginCommandValidator().Validate(new LoginCommand(email, "", "1.1.1.1"));
        Assert.False(result.IsValid);
    }

    [Theory]
    [InlineData("short1!A", true)]
    [InlineData("nouppercase1!", false)]
    [InlineData("NOLOWERCASE1!", false)]
    [InlineData("NoDigits!!", false)]
    [InlineData("NoSpecial123", false)]
    [InlineData("Sh1!", false)]
    public void Registration_enforces_the_password_policy(string password, bool expectedValid)
    {
        var result = new RegisterCommandValidator().Validate(
            new RegisterCommand("user@acme.test", password, "First", "Last", "1.1.1.1"));

        Assert.Equal(expectedValid, result.IsValid);
    }
}

public class EmailTemplateTests
{
    private readonly FileEmailTemplateService _service = new(NullLogger<FileEmailTemplateService>.Instance);

    [Fact]
    public async Task The_shipped_html_template_is_rendered_not_the_plain_text_fallback()
    {
        var (subject, html, plainText) = await _service.RenderAsync("password-reset", new Dictionary<string, string>
        {
            ["firstName"] = "Dana",
            ["resetUrl"] = "https://app.test/reset?token=abc",
            ["expiryMinutes"] = "60",
            ["tenantName"] = "Acme",
            ["AppName"] = "SaaS Forge"
        });

        // The templates were never copied to the build output, so every email silently degraded
        // to a dump of raw variable names.
        Assert.Contains("<!DOCTYPE html>", html);
        Assert.Equal("Reset your password", subject);

        // resetUrl is aliased onto the template's {{ResetUrl}} placeholder.
        Assert.Contains("https://app.test/reset?token=abc", html);
        Assert.Contains("SaaS Forge", html);
        Assert.Contains(DateTime.UtcNow.Year.ToString(), html);
        Assert.DoesNotContain("{{", html);
        Assert.DoesNotContain("<", plainText);
    }

    [Fact]
    public async Task A_value_containing_regex_substitution_syntax_is_inserted_literally()
    {
        var (_, html, _) = await _service.RenderAsync("password-reset", new Dictionary<string, string>
        {
            ["resetUrl"] = "https://app.test/reset?a=1$&b=2",
            ["AppName"] = "Do$&llar $1 Name",
            ["expiryMinutes"] = "60",
            ["tenantName"] = "Acme"
        });

        // "$" is a substitution marker in a regex replacement string; without escaping, a
        // supplied value could rewrite the surrounding markup.
        Assert.Contains("Do$&llar $1 Name", html);
        Assert.Contains("https://app.test/reset?a=1$&b=2", html);
    }

    [Fact]
    public async Task An_unknown_template_falls_back_instead_of_throwing()
    {
        var (subject, body, _) = await _service.RenderAsync("no-such-template", new Dictionary<string, string>
        {
            ["firstName"] = "Dana"
        });

        Assert.Equal("no-such-template", subject);
        Assert.Contains("Dana", body);
    }
}
