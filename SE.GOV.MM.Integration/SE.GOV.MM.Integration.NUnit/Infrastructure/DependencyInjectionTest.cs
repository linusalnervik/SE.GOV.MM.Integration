using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NUnit.Framework;
using SE.GOV.MM.Integration.Core.Interface;
using SE.GOV.MM.Integration.Infrastructure.Configuration;

namespace SE.GOV.MM.Integration.NUnit.Infrastructure;

[TestFixture]
public class DependencyInjectionTest
{
    [Test]
    public void AddMinaMeddelanden_FromConfiguration_BindsOptionsAndResolvesServices()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["MinaMeddelanden:AuthorityEndpoint"] = "https://authority.test/Authority",
            ["MinaMeddelanden:RecipientEndpoint"] = "https://recipient.test/Recipient/v3",
            ["MinaMeddelanden:Timeout"] = "00:02:00",
            ["MinaMeddelanden:Certificate:StoreSubjectName"] = "Kommun A",
        }).Build();

        using var provider = new ServiceCollection()
            .AddMinaMeddelanden(configuration.GetSection(MinaMeddelandenOptions.SectionName))
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        var options = provider.GetRequiredService<IOptions<MinaMeddelandenOptions>>().Value;
        Assert.That(options.AuthorityEndpoint, Is.EqualTo(new Uri("https://authority.test/Authority")));
        Assert.That(options.RecipientEndpoint, Is.EqualTo(new Uri("https://recipient.test/Recipient/v3")));
        Assert.That(options.Timeout, Is.EqualTo(TimeSpan.FromMinutes(2)));
        Assert.That(options.Certificate.StoreSubjectName, Is.EqualTo("Kommun A"));

        Assert.That(provider.GetRequiredService<IMessageService>(), Is.Not.Null);
        Assert.That(provider.GetRequiredService<IMinaMeddelandenClient>(), Is.Not.Null);
        Assert.That(provider.GetRequiredService<ISigningHandler>(), Is.Not.Null);
        Assert.That(provider.GetRequiredService<ISerializeHelper>(), Is.Not.Null);
        Assert.That(provider.GetRequiredService<ISigningCertificateProvider>(), Is.Not.Null);
    }

    [Test]
    public void AddMinaMeddelanden_InvalidTimeout_FailsValidation()
    {
        using var provider = new ServiceCollection()
            .AddMinaMeddelanden(o => o.Timeout = TimeSpan.Zero)
            .BuildServiceProvider();

        Assert.Throws<OptionsValidationException>(() => _ = provider.GetRequiredService<IOptions<MinaMeddelandenOptions>>().Value);
    }

    [Test]
    public void AddMinaMeddelanden_CustomCertificateProvider_IsKept()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ISigningCertificateProvider, CustomProvider>();

        using var provider = services.AddMinaMeddelanden(_ => { }).BuildServiceProvider();

        Assert.That(provider.GetRequiredService<ISigningCertificateProvider>(), Is.InstanceOf<CustomProvider>());
    }

    private sealed class CustomProvider : ISigningCertificateProvider
    {
        public System.Security.Cryptography.X509Certificates.X509Certificate2 GetCertificate() => throw new NotSupportedException();
    }
}
