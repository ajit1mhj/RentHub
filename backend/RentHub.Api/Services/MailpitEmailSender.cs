using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using RentHub.Application.Interfaces;

namespace RentHub.Api.Services;

public class MailpitEmailSender : IAccountEmailSender
{
    private readonly IWebHostEnvironment _environment;

    public MailpitEmailSender(
        IWebHostEnvironment environment)
    {
        _environment = environment;
    }

    public async Task SendAsync(
        string email,
        string subject,
        string body,
        CancellationToken cancellationToken = default)
    {
        if (!_environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                "Mailpit email delivery is development-only.");
        }

        var message = new MimeMessage();

        message.From.Add(
            new MailboxAddress(
                "RentHub",
                "no-reply@renthub.test"));

        message.To.Add(
            MailboxAddress.Parse(email));

        message.Subject = subject;

        message.Body = new TextPart("plain")
        {
            Text = body
        };

        using var client = new SmtpClient();

        client.Timeout = 10000;

        await client.ConnectAsync(
            "127.0.0.1",
            1025,
            SecureSocketOptions.None,
            cancellationToken);

        await client.SendAsync(
            message,
            cancellationToken);

        await client.DisconnectAsync(
            true,
            cancellationToken);
    }
}