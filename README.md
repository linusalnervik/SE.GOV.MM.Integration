# SE.GOV.MM.Integration

Unofficial .NET library for sending digital mail through **Mina meddelanden** (MM):
it signs a `SignedDelivery`, checks that the sender is registered and the recipient
can receive mail, seals the message and delivers it to the recipient's mailbox.

- `SE.GOV.MM.Integration.Core` – the message model and interfaces.
- `SE.GOV.MM.Integration.Infrastructure` – the implementation (WCF clients, XML signing).

Requires **.NET 10**. Upgrading from 1.x? See the migration guide in [CHANGELOG.md](CHANGELOG.md).

## Setup with dependency injection

`appsettings.json`:

```json
{
  "MinaMeddelanden": {
    "AuthorityEndpoint": "https://notarealhost.skatteverket.se/webservice/acc1accao/Authority",
    "RecipientEndpoint": "https://notarealhost.skatteverket.se/webservice/acc1accao/Recipient/v3",
    "Timeout": "00:01:00",
    "Certificate": {
      "Path": "certs/organisation.p12",
      "Password": "set via user secrets or Key Vault"
    }
  }
}
```

Use either `Certificate:Path` + `Certificate:Password` (a .p12/.pfx file) or
`Certificate:StoreSubjectName` (+ optional `StoreLocation`, default `LocalMachine`)
to read it from the Personal certificate store. Keep the password out of source control.

`Program.cs`:

```c#
builder.Services.AddMinaMeddelanden(builder.Configuration);
```

Then inject `IMessageService`:

```c#
public class MailSender(IMessageService messages)
{
    public Task<DeliveryResult> SendAsync(SignedDelivery delivery, CancellationToken ct) =>
        messages.DistributeSecureAsync(delivery, ct);
}
```

Options can also be set in code with `services.AddMinaMeddelanden(o => { ... })`.
To get the signing certificate from somewhere else (e.g. Azure Key Vault), register your
own `ISigningCertificateProvider` before calling `AddMinaMeddelanden`.

## Without dependency injection

```c#
var messages = MessageService.Create(new MinaMeddelandenOptions
{
    AuthorityEndpoint = new Uri("https://.../Authority"),
    RecipientEndpoint = new Uri("https://.../Recipient/v3"),
    Certificate = { Path = "organisation.p12", Password = password },
}, loggerFactory);
```

## What `IMessageService` does

| Method | Description |
| --- | --- |
| `DistributeSecureAsync(delivery)` | Signs the delivery if it is unsigned, checks the sender and recipient, seals and delivers. |
| `DistributeSecureAsync(delivery, senders, reachability)` | Same, but with senders and reachability you already fetched. |
| `GetSendersAsync()` | All senders registered in MM. |
| `IsUserReachableAsync(recipientId, senderOrgNr)` | The recipient's reachability, or `null` if MM returned nothing. |
| `IsValidSignature(xml)` | `true` if every signature in the document is valid for the certificate in its own KeyInfo. |

Failures from MM's rules throw `MinaMeddelandenException`; check its `Error`
(`SenderNotRegistered`, `RecipientNotReachable`, `SenderNotAccepted`, `RecipientHasNoMailbox`,
`CertificateNotFound`, `CertificateMissingPrivateKey`, `InvalidConfiguration`).
Network and SOAP faults are passed through as WCF's `CommunicationException`/`TimeoutException`.

## Tests

`dotnet test SE.GOV.MM.Integration` runs all tests offline. Tests marked `[Explicit]`
call MM's test environment and need your own certificate, set with environment variables:

```
MinaMeddelanden__AuthorityEndpoint=https://.../Authority
MinaMeddelanden__RecipientEndpoint=https://.../Recipient/v3
MinaMeddelanden__Certificate__Path=/path/to/your.p12
MinaMeddelanden__Certificate__Password=...
MM_TEST_RECIPIENT=<test personal identity number>
MM_TEST_SENDER=<your organisation number>
```

Run them with `dotnet test --filter "TestCategory=Integration"`.
