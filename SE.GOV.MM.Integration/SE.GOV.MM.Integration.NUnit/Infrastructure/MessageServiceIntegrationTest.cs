using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using SE.GOV.MM.Integration.Core.Interface;
using SE.GOV.MM.Integration.Infrastructure.Configuration;

namespace SE.GOV.MM.Integration.NUnit.Infrastructure;

/// <summary>
/// Calls Skatteverket's test environment. Explicit: run them by hand with your own test certificate.
/// Configure with environment variables (or user secrets), using the same keys as appsettings:
///   MinaMeddelanden__AuthorityEndpoint, MinaMeddelanden__RecipientEndpoint,
///   MinaMeddelanden__Certificate__Path, MinaMeddelanden__Certificate__Password
///   (or MinaMeddelanden__Certificate__StoreSubjectName)
/// and MM_TEST_RECIPIENT / MM_TEST_SENDER for the reachability test.
/// </summary>
[TestFixture]
[Explicit("Needs Skatteverket's test environment and a certificate registered there")]
[Category("Integration")]
public class MessageServiceIntegrationTest
{
    private ServiceProvider provider = null!;
    private IMessageService service = null!;

    [OneTimeSetUp]
    public void Setup()
    {
        var configuration = new ConfigurationBuilder().AddEnvironmentVariables().Build();
        provider = new ServiceCollection()
            .AddMinaMeddelanden(configuration.GetSection(MinaMeddelandenOptions.SectionName))
            .BuildServiceProvider();
        service = provider.GetRequiredService<IMessageService>();
    }

    [OneTimeTearDown]
    public void TearDown() => provider.Dispose();

    [Test]
    public async Task GetSenders_ReturnsRegisteredSenders()
    {
        var senders = await service.GetSendersAsync();

        Assert.That(senders, Is.Not.Empty);
    }

    [Test]
    public async Task IsUserReachable_KnownTestRecipient_ReturnsStatus()
    {
        var recipient = Environment.GetEnvironmentVariable("MM_TEST_RECIPIENT") ?? "197710182382";
        var sender = Environment.GetEnvironmentVariable("MM_TEST_SENDER") ?? "162120001355";

        var status = await service.IsUserReachableAsync(recipient, sender);

        Assert.That(status, Is.Not.Null);
    }

    [Test]
    public async Task DistributeSecure_TestMessage_IsDelivered()
    {
        var result = await service.DistributeSecureAsync(TestData.LoadUnsignedDelivery());

        Assert.That(result.Status, Is.Not.Null);
    }
}
