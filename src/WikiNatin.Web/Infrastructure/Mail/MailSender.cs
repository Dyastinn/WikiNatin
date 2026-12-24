using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace WikiNatin.Web.Infrastructure;

// Sends one email, as plain text. It waits for the mail server, so call it in the background and not while a page loads.
public class MailSender(IOptions<MailSettings> options)
{
    private const int TimeoutMilliseconds = 30_000;
    private const int PortWithTls = 465;

    public bool IsOn => options.Value.IsOn;

    // An error of it can have the address of the person in it, so don't log its message.
    public async Task SendAsync(string to, string subject, string text, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        using var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(settings.From!));
        message.To.Add(new MailboxAddress("", to));
        message.Subject = subject;
        message.Headers.Add("Auto-Submitted", "auto-generated"); // So nobody's "I'm on holiday" answers it.
        message.Body = new TextPart("plain") { Text = text };

        using var client = new SmtpClient { Timeout = TimeoutMilliseconds };
        await client.ConnectAsync(settings.Host!, settings.Port, GetSecurity(settings), cancellationToken);
        if (!string.IsNullOrEmpty(settings.User))
        {
            await client.AuthenticateAsync(settings.User, settings.Password ?? "", cancellationToken);
        }

        await client.SendAsync(message, cancellationToken);
        await client.DisconnectAsync(quit: true, cancellationToken);
    }

    // StartTls gives an error when the server can't encrypt. StartTlsWhenAvailable would send it anyway.
    private static SecureSocketOptions GetSecurity(MailSettings settings) => settings switch
    {
        { Security: MailSecurity.None } => SecureSocketOptions.None,
        { Port: PortWithTls } => SecureSocketOptions.SslOnConnect,
        _ => SecureSocketOptions.StartTls,
    };
}
