using Azure.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Mail;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace RPA.Inspections.Workbench.Services
{
    // Sends through Microsoft Graph (users/{mailbox}/sendMail) using a managed identity instead of SMTP or a
    // pickup directory. Nothing is sent, and no error is raised, unless Mail__Enabled is true.
    public class SendService : ISendService
    {
        private static readonly HttpClient SharedClient = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };

        private readonly IConfiguration configuration;
        private readonly ILogger<SendService> logger;
        private readonly TokenCredential credential;
        private readonly HttpClient client;

        public SendService(IConfiguration configuration, ILogger<SendService> logger = null)
            : this(configuration, logger, null, SharedClient)
        {
        }

        // Lets tests supply the token and HTTP handler; production reads the credential from the settings.
        internal SendService(IConfiguration configuration, ILogger<SendService> logger, TokenCredential credential, HttpClient client)
        {
            this.configuration = configuration;
            this.logger = logger;
            this.credential = credential;
            this.client = client;
        }

        public void sendEmail(MailMessage mail)
        {
            var settings = MailSettings.From(configuration);
            if (!settings.Enabled)
            {
                logger?.LogWarning("Mail is disabled (Mail__Enabled is not true); an email was not sent.");
                return;
            }

            if (mail.Attachments.Count > 0)
                throw new NotSupportedException("Attachments are not supported by the Graph mail sender.");

            string mailbox = !string.IsNullOrWhiteSpace(settings.SenderMailbox) ? settings.SenderMailbox : mail.From?.Address;
            if (string.IsNullOrWhiteSpace(mailbox))
                throw new InvalidOperationException("Set Mail__SenderMailbox to the Exchange Online mailbox that sends the email.");

            SendAsync(credential ?? settings.CreateCredential(), mailbox.Trim(), mail).GetAwaiter().GetResult();
        }

        private async Task SendAsync(TokenCredential tokenCredential, string mailbox, MailMessage mail)
        {
            var token = await tokenCredential.GetTokenAsync(
                new TokenRequestContext(new[] { "https://graph.microsoft.com/.default" }), CancellationToken.None).ConfigureAwait(false);
            using var request = new HttpRequestMessage(HttpMethod.Post,
                "https://graph.microsoft.com/v1.0/users/" + Uri.EscapeDataString(mailbox) + "/sendMail");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
            var payload = new
            {
                message = new
                {
                    subject = mail.Subject,
                    body = new { contentType = mail.IsBodyHtml ? "HTML" : "Text", content = mail.Body },
                    toRecipients = Recipients(mail.To),
                    ccRecipients = Recipients(mail.CC),
                    bccRecipients = Recipients(mail.Bcc),
                    replyTo = Recipients(mail.ReplyToList)
                },
                saveToSentItems = false
            };
            request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            using var response = await client.SendAsync(request).ConfigureAwait(false);
            if (response.StatusCode != HttpStatusCode.Accepted)
                throw new InvalidOperationException($"Graph mail submission failed (HTTP {(int)response.StatusCode}).");
        }

        private static object[] Recipients(MailAddressCollection addresses) =>
            addresses.Select(a => (object)new { emailAddress = new { address = a.Address } }).ToArray();
    }
}
