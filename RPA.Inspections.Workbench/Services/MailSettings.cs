using Azure.Core;
using Azure.Identity;
using Microsoft.Extensions.Configuration;
using System;

namespace RPA.Inspections.Workbench.Services
{
    // Mail goes through Microsoft Graph with a user-assigned managed identity; there is no mail password.
    public sealed class MailSettings
    {
        public bool Enabled { get; private set; }
        public string ManagedIdentityClientId { get; private set; }
        public string SenderMailbox { get; private set; }

        public static MailSettings From(IConfiguration configuration)
        {
            string value = configuration["Mail:Enabled"];
            bool enabled = false;
            if (!string.IsNullOrWhiteSpace(value) && !bool.TryParse(value, out enabled))
                throw new InvalidOperationException("Mail__Enabled must be true or false.");

            string identity = configuration["Mail:ManagedIdentityClientId"];
            if (enabled && (!Guid.TryParse(identity, out Guid clientId) || clientId == Guid.Empty))
                throw new InvalidOperationException("Mail__ManagedIdentityClientId must identify the user-assigned managed identity when mail is enabled.");

            return new MailSettings
            {
                Enabled = enabled,
                ManagedIdentityClientId = identity,
                SenderMailbox = configuration["Mail:SenderMailbox"]
            };
        }

        public TokenCredential CreateCredential() =>
            new ManagedIdentityCredential(ManagedIdentityId.FromUserAssignedClientId(ManagedIdentityClientId));
    }
}
