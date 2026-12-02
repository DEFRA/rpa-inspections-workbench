using Azure.Core;
using Microsoft.Extensions.Configuration;
using NUnit.Framework;
using RPA.Inspections.Workbench.Services;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Mail;
using System.Threading;
using System.Threading.Tasks;

namespace RPA.Inspections.Workbench.Tests.Services
{
    [TestFixture]
    public class SendServiceTests
    {
        private const string ClientId = "11111111-1111-1111-1111-111111111111";

        private sealed class FakeCredential : TokenCredential
        {
            public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
                new AccessToken("test-token", DateTimeOffset.UtcNow.AddHours(1));

            public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
                new ValueTask<AccessToken>(GetToken(requestContext, cancellationToken));
        }

        private sealed class RecordingHandler : HttpMessageHandler
        {
            public HttpRequestMessage Request;
            public string Body;
            public HttpStatusCode Status = HttpStatusCode.Accepted;

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Request = request;
                Body = await request.Content.ReadAsStringAsync(cancellationToken);
                return new HttpResponseMessage(Status);
            }
        }

        private static IConfiguration Config(params (string Key, string Value)[] values)
        {
            var data = new Dictionary<string, string>();
            foreach (var (key, value) in values) data[key] = value;
            return new ConfigurationBuilder().AddInMemoryCollection(data).Build();
        }

        private static MailMessage Message()
        {
            var mail = new MailMessage("SVC_IDT_SSIS@rpa.gov.uk", "to@example.test")
            {
                Subject = "Subject",
                Body = "<p>Body</p>",
                IsBodyHtml = true
            };
            mail.CC.Add("cc@example.test");
            return mail;
        }

        [Test]
        public void DisabledMailSendsNothingAndDoesNotThrow()
        {
            var handler = new RecordingHandler();
            var service = new SendService(Config(), null, new FakeCredential(), new HttpClient(handler));

            Assert.DoesNotThrow(() => service.sendEmail(Message()));
            Assert.That(handler.Request, Is.Null);
        }

        [Test]
        public void EnabledMailPostsToGraphAsTheSenderMailbox()
        {
            var handler = new RecordingHandler();
            var service = new SendService(
                Config(("Mail:Enabled", "true"), ("Mail:ManagedIdentityClientId", ClientId)),
                null, new FakeCredential(), new HttpClient(handler));

            service.sendEmail(Message());

            Assert.That(handler.Request.RequestUri.AbsoluteUri,
                Is.EqualTo("https://graph.microsoft.com/v1.0/users/SVC_IDT_SSIS%40rpa.gov.uk/sendMail"));
            Assert.That(handler.Request.Headers.Authorization.Parameter, Is.EqualTo("test-token"));
            Assert.That(handler.Body, Does.Contain("\"contentType\":\"HTML\"").And.Contain("to@example.test")
                .And.Contain("cc@example.test").And.Contain("\"saveToSentItems\":false"));
        }

        [Test]
        public void ConfiguredSenderMailboxOverridesTheFromAddress()
        {
            var handler = new RecordingHandler();
            var service = new SendService(
                Config(("Mail:Enabled", "true"), ("Mail:ManagedIdentityClientId", ClientId), ("Mail:SenderMailbox", "shared@example.test")),
                null, new FakeCredential(), new HttpClient(handler));

            service.sendEmail(Message());

            Assert.That(handler.Request.RequestUri.AbsoluteUri, Does.Contain("/users/shared%40example.test/sendMail"));
        }

        [Test]
        public void GraphRejectionIsReportedWithoutLeakingTheMessage()
        {
            var handler = new RecordingHandler { Status = HttpStatusCode.Forbidden };
            var service = new SendService(
                Config(("Mail:Enabled", "true"), ("Mail:ManagedIdentityClientId", ClientId)),
                null, new FakeCredential(), new HttpClient(handler));

            var error = Assert.Throws<InvalidOperationException>(() => service.sendEmail(Message()));
            Assert.That(error.Message, Does.Contain("HTTP 403").And.Not.Contain("to@example.test"));
        }

        [TestCase("maybe", ClientId)]
        [TestCase("true", "")]
        [TestCase("true", "not-a-guid")]
        public void InvalidSettingsAreRejected(string enabled, string clientId)
        {
            var service = new SendService(
                Config(("Mail:Enabled", enabled), ("Mail:ManagedIdentityClientId", clientId)),
                null, new FakeCredential(), new HttpClient(new RecordingHandler()));

            Assert.Throws<InvalidOperationException>(() => service.sendEmail(Message()));
        }

        [Test]
        public void AttachmentsAreRefusedRatherThanDropped()
        {
            var mail = Message();
            mail.Attachments.Add(new Attachment(new System.IO.MemoryStream(new byte[] { 1 }), "a.txt"));
            var service = new SendService(
                Config(("Mail:Enabled", "true"), ("Mail:ManagedIdentityClientId", ClientId)),
                null, new FakeCredential(), new HttpClient(new RecordingHandler()));

            Assert.Throws<NotSupportedException>(() => service.sendEmail(mail));
        }
    }
}
