#nullable enable
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using SaaSForge.Application.Common.Interfaces;

namespace SaaSForge.Infrastructure.Email;

public class FileEmailTemplateService : IEmailTemplateService
{
    private readonly ILogger<FileEmailTemplateService> _logger;
    private const string TemplateDir = "EmailTemplates";

    private static readonly Regex UnresolvedPlaceholderRegex =
        new(@"\{\{\s*([A-Za-z0-9_]+)\s*\}\}", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly IReadOnlyDictionary<string, string> TemplateAliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["password-reset"] = "PasswordReset",
        ["email-verification"] = "EmailVerification",
        ["password-changed"] = "PasswordChanged"
    };

    private static readonly IReadOnlyDictionary<string, string> DefaultSubjects = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["password-reset"] = "Reset your password",
        ["email-verification"] = "Verify your email address",
        ["password-changed"] = "Your password was changed"
    };

    public FileEmailTemplateService(ILogger<FileEmailTemplateService> logger)
    {
        _logger = logger;
    }

    public async Task<(string Subject, string HtmlBody, string PlainText)> RenderAsync(
        string templateName, Dictionary<string, string> variables, CancellationToken ct = default)
    {
        var resolvedTemplateName = TemplateAliases.GetValueOrDefault(templateName, templateName);
        var templatePath = ResolveTemplatePath(resolvedTemplateName);

        if (!File.Exists(templatePath))
        {
            _logger.LogWarning("Email template not found: {TemplateName}", templateName);
            // Fallback: return variables as plain text
            var sb = new StringBuilder();
            foreach (var kvp in variables)
                sb.AppendLine($"{kvp.Key}: {kvp.Value}");
            return (DefaultSubjects.GetValueOrDefault(templateName, templateName), sb.ToString(), sb.ToString());
        }

        var html = await File.ReadAllTextAsync(templatePath, ct);
        var subject = DefaultSubjects.GetValueOrDefault(templateName, resolvedTemplateName);

        var normalizedVariables = NormalizeVariables(variables);
        foreach (var kvp in normalizedVariables)
        {
            html = Regex.Replace(
                html,
                "{{\\s*" + Regex.Escape(kvp.Key) + "\\s*}}",
                // "$" is a substitution marker in a replacement string, so a user-supplied value
                // containing e.g. "$&" or "$1" would be expanded instead of inserted verbatim.
                kvp.Value.Replace("$", "$$"),
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

            if (kvp.Key.Equals("Subject", StringComparison.OrdinalIgnoreCase))
                subject = kvp.Value;
        }

        // Any placeholder the caller did not supply is removed rather than shipped verbatim:
        // a recipient should never see a literal "{{Year}}" in their email.
        var unresolved = UnresolvedPlaceholderRegex.Matches(html)
            .Select(m => m.Groups[1].Value)
            .Distinct()
            .ToList();

        if (unresolved.Count > 0)
        {
            _logger.LogWarning("Template {TemplateName} has unresolved placeholders: {Placeholders}",
                templateName, string.Join(", ", unresolved));
            html = UnresolvedPlaceholderRegex.Replace(html, string.Empty);
        }

        // Strip HTML tags for plain text version
        var plainText = Regex.Replace(html, "<[^>]+>", "").Trim();

        return (subject, html, plainText);
    }

    /// <summary>
    /// Looks for the template next to the assembly first and only then in the process working
    /// directory: when the API is hosted the working directory is frequently not the app folder,
    /// which silently downgraded every email to the plain-text fallback.
    /// </summary>
    private static string ResolveTemplatePath(string resolvedTemplateName)
    {
        var fileName = $"{resolvedTemplateName}.html";
        var searchRoots = new[]
        {
            Path.Combine(AppContext.BaseDirectory, TemplateDir),
            Path.Combine(Directory.GetCurrentDirectory(), TemplateDir)
        };

        foreach (var root in searchRoots)
        {
            var candidate = Path.Combine(root, fileName);
            if (File.Exists(candidate))
                return candidate;

            if (!Directory.Exists(root))
                continue;

            // Case-insensitive fallback for case-sensitive file systems (Linux containers).
            var match = Directory
                .EnumerateFiles(root, "*.html")
                .FirstOrDefault(path => Path.GetFileNameWithoutExtension(path)
                    .Equals(resolvedTemplateName, StringComparison.OrdinalIgnoreCase));

            if (match is not null)
                return match;
        }

        return Path.Combine(searchRoots[0], fileName);
    }

    private static Dictionary<string, string> NormalizeVariables(Dictionary<string, string> variables)
    {
        var normalized = new Dictionary<string, string>(variables, StringComparer.OrdinalIgnoreCase);

        // Every shipped template has a {{Year}} in its footer, so supply it here rather than
        // relying on each caller to remember.
        if (!normalized.ContainsKey("Year"))
            normalized["Year"] = DateTime.UtcNow.Year.ToString();

        AddAlias(normalized, "resetUrl", "ResetUrl");
        AddAlias(normalized, "verifyUrl", "VerificationUrl");
        AddAlias(normalized, "changedAt", "ChangedAt");
        AddAlias(normalized, "tenantName", "TenantName");
        AddAlias(normalized, "firstName", "FirstName");
        AddAlias(normalized, "expiryMinutes", "ExpiryMinutes");
        AddAlias(normalized, "supportEmail", "SupportEmail");

        return normalized;
    }

    private static void AddAlias(Dictionary<string, string> variables, string source, string alias)
    {
        if (variables.TryGetValue(source, out var value) && !variables.ContainsKey(alias))
        {
            variables[alias] = value;
        }
    }
}
