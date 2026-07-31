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
        var templatePath = Path.Combine(Directory.GetCurrentDirectory(), TemplateDir, $"{resolvedTemplateName}.html");

        var templateDirectory = Path.Combine(Directory.GetCurrentDirectory(), TemplateDir);
        if (!File.Exists(templatePath) && Directory.Exists(templateDirectory))
        {
            templatePath = Directory
                .EnumerateFiles(templateDirectory, "*.html")
                .FirstOrDefault(path => Path.GetFileNameWithoutExtension(path).Equals(resolvedTemplateName, StringComparison.OrdinalIgnoreCase))
                ?? templatePath;
        }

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
                kvp.Value,
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

            if (kvp.Key.Equals("Subject", StringComparison.OrdinalIgnoreCase))
                subject = kvp.Value;
        }

        // Strip HTML tags for plain text version
        var plainText = Regex.Replace(html, "<[^>]+>", "").Trim();

        return (subject, html, plainText);
    }

    private static Dictionary<string, string> NormalizeVariables(Dictionary<string, string> variables)
    {
        var normalized = new Dictionary<string, string>(variables, StringComparer.OrdinalIgnoreCase);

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
