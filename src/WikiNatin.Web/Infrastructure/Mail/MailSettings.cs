using System.Net.Mail;
using Microsoft.Extensions.Options;

namespace WikiNatin.Web.Infrastructure;

public enum MailSecurity
{
    // Encrypted, and never sent when the mail server can't do that.
    Tls,

    // For a mail server in your own network that can't encrypt.
    None,
}

// The "Mail" part of the configuration (SMTP_ and MAIL_FROM in .env). Without a host, the wiki sends no email.
public class MailSettings
{
    public string? Host { get; set; }

    public int Port { get; set; } = 587;

    public string? User { get; set; }

    public string? Password { get; set; }

    // Who the emails are from.
    public string? From { get; set; }

    public MailSecurity Security { get; set; }

    public bool IsOn => !string.IsNullOrWhiteSpace(Host);
}

// Stops the app when it starts, instead of when the first person needs an email.
public class MailSettingsCheck(IConfiguration configuration) : IValidateOptions<MailSettings>
{
    public ValidateOptionsResult Validate(string? name, MailSettings settings)
    {
        if (!settings.IsOn)
        {
            return ValidateOptionsResult.Skip;
        }

        var errors = new List<string>();
        if (PublicAddress.Read(configuration) is null)
        {
            errors.Add("SMTP_HOST also needs PUBLIC_ADDRESS, for the links in the emails.");
        }

        if (!MailAddress.TryCreate(settings.From, out _))
        {
            errors.Add("SMTP_HOST also needs MAIL_FROM, such as wiki@example.com.");
        }

        if (settings.Port is < 1 or > 65535)
        {
            errors.Add("SMTP_PORT must be a number from 1 to 65535.");
        }

        if (settings.Security == MailSecurity.None && !string.IsNullOrEmpty(settings.Password))
        {
            errors.Add("SMTP_SECURITY=none would send SMTP_PASSWORD without encryption. Remove one of them.");
        }

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}
