# Changelog

## 2.0.0 (SE.GOV.MM.Integration.Core and SE.GOV.MM.Integration.Infrastructure)

A major release: .NET 10 only, a new API built on dependency injection and
`IOptions`, and every known bug fix. Code written for 1.x must be changed; the
[migration guide](#migrating-from-1x) below shows each old call next to its replacement.

### Breaking changes

**Platform and packages**

- **Only .NET 10 is supported.** `net8.0` and `net9.0` are dropped (Microsoft ended
  support for .NET 8 and 9 on 10 November 2026). Stay on Core 1.0.12 /
  Infrastructure 1.0.22 if you cannot move to .NET 10.
- **Core and Infrastructure are released together.** Infrastructure 2.0.0 depends on
  Core 2.0.0 (it used to point to Core 1.0.12). Do not mix 1.x and 2.x packages.
- **Removed dependencies:** `Enums.NET`, and the unused WCF packages
  `System.ServiceModel.Duplex`, `System.ServiceModel.Security` and
  `System.ServiceModel.NetTcp`. Add them yourself if your own code used them.
- **New dependency:** `Microsoft.Extensions.Options.ConfigurationExtensions`.
- **Raised minimum versions:** Microsoft.Extensions.Logging(.Abstractions) 9.0.9 → 11.0.1,
  System.Security.Cryptography.Xml 9.0.15 → 11.0.1,
  System.ServiceModel.Http/Primitives 8.1.2 → 10.1.0.

**API**

- `MessageService` is created by DI (`services.AddMinaMeddelanden(...)`) or by
  `MessageService.Create(options)`. The public constructors `MessageService()` and
  `MessageService(ILogger)` are gone.
- Endpoints, certificate and timeout are configuration (`MinaMeddelandenOptions`,
  section `MinaMeddelanden`), no longer arguments on every call.
- All async methods end in `Async`, use PascalCase and take a `CancellationToken`.
- `GetSenders` returns `IReadOnlyList<Sender>` instead of `Sender[]`.
- `IsUserReachableInFaRV3` is replaced by `IsUserReachableAsync`, which returns one
  `ReachabilityStatus?` (the first one MM returned) instead of an array.
- `handleIsUserReachableInFaRV3` and the public `timeoutInSeconds` field are removed.
- `IMessageService.IsValidSignature` is synchronous (`bool`, not `Task<bool>`).
- Errors from MM's rules throw `MinaMeddelandenException` with an `Error` value instead
  of `System.Exception`. WCF faults are no longer wrapped in `System.Exception`; you get
  the original `CommunicationException`/`TimeoutException`.
- `CertificateHelper`/`ICertificateHelper` are replaced by the static `CertificateLoader`
  and the `ISigningCertificateProvider` interface.
- `SigningHandler` no longer stores a certificate: the constructor `SigningHandler(X509Certificate2)`
  is gone and `SignXmlDocument` requires the certificate.
- `SerializeHelper` methods are renamed and the namespace argument is optional (see below).
- `Enums.DefaultNamespace`/`Enums.TagName` are replaced by the constants
  `MessageNamespaces.V3` and `TagNames.Delivery`/`TagNames.Seal`.
- Interfaces live in `SE.GOV.MM.Integration.Core.Interface`; the duplicate
  `ISigningHandler` in Infrastructure is removed. The WCF wrapper `MessageHandler` is
  now `MinaMeddelandenClient` behind `IMinaMeddelandenClient`.
- Nullable reference types are enabled; parameters that must not be null throw
  `ArgumentNullException`.

**Behaviour**

- **Timeout is now really in seconds.** 1.x used `TimeSpan.FromMinutes(timeoutInSeconds)`,
  so the default "60 seconds" was 60 minutes. The default is now 60 seconds;
  set `MinaMeddelanden:Timeout` if you need longer.
- **Signature validation checks each signature against its own certificate.** 1.x checked
  every signature against the first certificate in the document, so a `SealedDelivery`
  with the sender's and the sealer's signatures was rejected. A signature inside
  `SignedDelivery` is checked against that element, as it was signed.
  `IsValidSignature(xml, trustedCertificates)` also checks that every signer is one you trust.
- The delivery is validated (header, sender, recipient) before it is signed, and missing
  configuration is reported before anything is sent.

### Fixes

- Exceptions are rethrown with `throw;`, so stack traces are kept.
- Signing uses `GetRSAPrivateKey()` instead of the obsolete `PrivateKey`, and a certificate
  without a private key gives `CertificateMissingPrivateKey` up front.
- WCF clients are always closed, or aborted after a failure, so connections are not leaked.
- Certificates are loaded with `X509CertificateLoader` (the old constructors are obsolete).
  PKCS#12 files that repeat attributes, like the ExpiTrust test certificates, still load.
- Logging uses source-generated `LoggerMessage` methods.
- NuGet packages include the icon and README (`PackageIconUrl` was deprecated).

### Security

- Fixes the known high-severity advisories in `System.Security.Cryptography.Xml`
  (9.0.15 and the transitive 8.0.2 from WCF 8.1.2) and `System.Security.Cryptography.Pkcs`.
  `dotnet list package --vulnerable --include-transitive` reports no hits.

### Unchanged

- The message model (`SignedDelivery`, `SealedDelivery`, `DeliveryResult`, `Sender`,
  `ReachabilityStatus` …) is the same generated code with the same namespaces.
- The XML that is signed and sent is the same. `Seal.ReceivedTime` is still sent as a
  date (`xs:date` in MM's schema).

### Repository

- CI (GitHub Actions) builds, runs the tests and fails on vulnerable NuGet packages, on
  every push/PR and every Monday. Dependabot proposes updates weekly.
- Tests cover every public method offline with fakes and self-signed certificates, and
  run on Windows, Linux and macOS. `[Explicit]` integration tests run against MM's test
  environment with your own certificate (see README).

## Migrating from 1.x

### 1. Update packages and target framework

```xml
<TargetFramework>net10.0</TargetFramework>
...
<PackageReference Include="SE.GOV.MM.Integration.Infrastructure" Version="2.0.0" />
<!-- If you reference Core directly, it must be 2.0.0 too. -->
```

Remove any `Enums.NET` reference you only had because of this library.

### 2. Move endpoints and certificate to configuration

```json
{
  "MinaMeddelanden": {
    "AuthorityEndpoint": "https://.../Authority",
    "RecipientEndpoint": "https://.../Recipient/v3",
    "Timeout": "00:01:00",
    "Certificate": { "Path": "certs/organisation.p12", "Password": "<secret>" }
  }
}
```

For a certificate in the Windows store use
`"Certificate": { "StoreSubjectName": "<subject>", "StoreLocation": "LocalMachine" }`.

### 3. Register the services

```c#
// Program.cs
builder.Services.AddMinaMeddelanden(builder.Configuration);
```

Where you used `new MessageService(logger)`, inject `IMessageService` instead.
Without DI: `var service = MessageService.Create(options, loggerFactory);`

To pass an `X509Certificate2` you already have (1.x overloads that took a certificate),
register your own provider before `AddMinaMeddelanden`:

```c#
public sealed class MyCertificateProvider(X509Certificate2 certificate) : ISigningCertificateProvider
{
    public X509Certificate2 GetCertificate() => certificate;
}

builder.Services.AddSingleton<ISigningCertificateProvider>(new MyCertificateProvider(myCertificate));
builder.Services.AddMinaMeddelanden(builder.Configuration);
```

### 4. Change the calls

**Send a message**

```c#
// 1.x – any of the three overloads
var service = new MessageService(logger);
service.timeoutInSeconds = 120;
var result = await service.distributeSecure(signedDelivery, recipientUrl, authorityUrl, certPath, certPassword);
var result = await service.distributeSecure(signedDelivery, recipientUrl, authorityUrl, "CN=My Org");
var result = await service.distributeSecure(signedDelivery, recipientUrl, authorityUrl, certificate);

// 2.0 – endpoints, certificate and timeout come from configuration
var result = await messageService.DistributeSecureAsync(signedDelivery, cancellationToken);
```

**Send with senders and reachability you already have**

```c#
// 1.x
var result = await service.distributeSecure(signedDelivery, senders, reachability, certificate);

// 2.0
var result = await messageService.DistributeSecureAsync(signedDelivery, senders, reachability, cancellationToken);
```

**Registered senders**

```c#
// 1.x
Sender[] senders = await service.GetSenders(authorityUrl, certificate);

// 2.0
IReadOnlyList<Sender> senders = await messageService.GetSendersAsync(cancellationToken);
```

**Recipient reachability**

```c#
// 1.x – three overloads, returned an array
ReachabilityStatus[] statuses = await service.IsUserReachableInFaRV3(recipientId, senderOrgNr, recipientUrl, certPath, password);
var status = statuses?.FirstOrDefault();

// 2.0
ReachabilityStatus? status = await messageService.IsUserReachableAsync(recipientId, senderOrgNr, cancellationToken);
```

**Validate a signature**

```c#
// 1.x
bool valid = await service.IsValidSignature(xml);

// 2.0
bool valid = messageService.IsValidSignature(xml);
// or, checking the signers too:
bool trusted = signingHandler.IsValidSignature(xml, trustedCertificates);
```

**Handle errors**

```c#
// 1.x
catch (Exception ex) when (ex.Message.Contains("not reachable")) { ... }

// 2.0
catch (MinaMeddelandenException ex) when (ex.Error == MinaMeddelandenError.RecipientNotReachable) { ... }
catch (CommunicationException ex) { /* network or SOAP fault from MM */ }
```

Mapping of the old messages: "Sender is not registered" → `SenderNotRegistered`,
"Recipient is not reachable" → `RecipientNotReachable`, "does not accept sender" →
`SenderNotAccepted`, "does not have an account in FaR" → `RecipientHasNoMailbox`.

### 5. If you used the helpers directly

| 1.x | 2.0 |
| --- | --- |
| `new CertificateHelper(logger).GetXMLSigningCertificateFromUrl(path, pw)` | `CertificateLoader.LoadFromFile(path, pw)` |
| `new CertificateHelper(logger).GetXMLSigningCertificateFromStore(subject)` | `CertificateLoader.LoadFromStore(subject, StoreLocation.LocalMachine)` |
| `new SigningHandler(cert).SignXmlDocument(xml, tag)` | `new SigningHandler().SignXmlDocument(xml, tag, cert)` |
| `Enums.TagName.Delivery.AsString(EnumFormat.Description)` | `TagNames.Delivery` |
| `Enums.DefaultNamespace.v3.AsString(EnumFormat.Description)` | `MessageNamespaces.V3` |
| `serializeHelper.SerializeToXmlDocumentV3(delivery, ns)` | `serializeHelper.Serialize(delivery)` |
| `serializeHelper.DeserializeXmlToSignedDeliveryV3(xml, ns)` | `serializeHelper.DeserializeSignedDelivery(xml)` |
| `serializeHelper.DeserializeXmlToSealedDeliveryV3(xml, ns)` | `serializeHelper.DeserializeSealedDelivery(xml)` |
| `SE.GOV.MM.Integration.Infrastructure.Handler.ISigningHandler` | `SE.GOV.MM.Integration.Core.Interface.ISigningHandler` |

All of these are also registered in DI (`ISigningHandler`, `ISerializeHelper`,
`ISigningCertificateProvider`, `IMinaMeddelandenClient`).

### 6. Check your timeout

If you relied on calls being allowed to run for up to an hour (the 1.x bug), set
`MinaMeddelanden:Timeout` explicitly; the new default is 60 seconds.
