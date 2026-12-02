using Moq;
using NUnit.Framework;
using RPA.Inspections.Workbench.Helpers;
using RPA.Inspections.Workbench.Models;
using RPA.Inspections.Workbench.Services;
using RPA.Inspections.Workbench.SL;
using RPA.Inspections.Workbench.Tests.DAL.Mock;
using RPA.Inspections.Workbench.Tests.Factory;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Mail;
using Microsoft.Extensions.Configuration;
using System.Text;
using System.Threading.Tasks;

namespace RPA.Inspections.Workbench.Tests.Services
{
    [TestFixture]
    [Category("Mail Service")]
    public class MailServiceTests
    {
        MockWorkbenchContext context;
        MockPeopleContext peopleContext;


        IMailService mailService;
        Mock<ISendService> sendService;



        [SetUp]
        public void Setup()
        {
            context = new MockWorkbenchContext();
            peopleContext = new MockPeopleContext();
            sendService = new Mock<ISendService>();
            mailService = new MailService(context.Context);
        }

        [Test]

        public void Test_MailInspector_creates_email()
        {
            //Arrange

            Holding holding = context.Context.Holding.Where(x => x.holdingId == Guid.Parse("C741904A-5C65-4D12-848D-284BF2D4AF70")).First();
            PackRequested packRequested = context.Context.PackRequested.Where(x => x.packRequestedId == Guid.Parse("A4609495-1FA5-4BEB-9B09-00777D219F31")).First();

            //Act

            var result = mailService.GenerateInspectorEmail(holding, packRequested);

            //Assert

            Assert.AreEqual(result.Subject, "Pack Generated: 01/011/1003");
        }

        static MailMessage InspectorEmail(MockWorkbenchContext ctx, string baseUrl)
        {
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string> { ["Workbench:BaseUrl"] = baseUrl })
                .Build();
            var holding = ctx.Context.Holding.First(x => x.holdingId == Guid.Parse("C741904A-5C65-4D12-848D-284BF2D4AF70"));
            var request = ctx.Context.PackRequested.First(x => x.packRequestedId == Guid.Parse("A4609495-1FA5-4BEB-9B09-00777D219F31"));
            return new MailService(ctx.Context, config).GenerateInspectorEmail(holding, request);
        }

        [Test]
        public void Test_MailInspector_links_to_configured_base_url()
        {
            var result = InspectorEmail(context, "https://workbench.example.gov.uk/");

            StringAssert.Contains("<a href=\"https://workbench.example.gov.uk/\">Click Here</a>", result.Body);
            StringAssert.DoesNotContain("d3vmprwwas001", result.Body);
        }

        [Test]
        public void Test_MailInspector_omits_link_when_base_url_not_configured()
        {
            var result = InspectorEmail(context, "");

            StringAssert.DoesNotContain("<a href", result.Body);
            StringAssert.Contains("has now been Generated.", result.Body);
        }

        [Test]
        public void Test_MailInspector_rejects_non_http_base_url()
        {
            Assert.Throws<InvalidOperationException>(() => InspectorEmail(context, "javascript:alert(1)"));
        }

        [Test]

        [Ignore("The recipient address in MailService.sendPackRequest is redacted in the repository; the method is no longer used.")]
        public void Test_sendPackRequest_creates_email()
        {
            //Arrange

            Guid holdingId = Guid.Parse("A6EFE560-FE03-40A2-94CF-00368986EDE2");

            //Act

            var result = mailService.sendPackRequest("01/011/1010", holdingId);

            //Assert

            Assert.AreEqual(result.Subject, "II-0-417");
            Assert.AreEqual(result.Body, "01/011/1010");

        }




    }
}

