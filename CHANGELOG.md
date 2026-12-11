# Changelog

## 2.0.0 (SE.GOV.MM.Integration.Core and SE.GOV.MM.Integration.Infrastructure)

### Breaking changes

- **Only .NET 10 is supported.** Both packages target `net10.0` only.
  `net8.0` and `net9.0` are dropped; Microsoft ended support for .NET 8 and
  .NET 9 on 10 November 2026. Projects on .NET 8/9 must stay on Core 1.0.12 /
  Infrastructure 1.0.22, or move to .NET 10.
- **Unused WCF packages removed from Infrastructure:** `System.ServiceModel.Duplex`,
  `System.ServiceModel.Security` and `System.ServiceModel.NetTcp` are no longer
  dependencies. The library never used them. If your project uses types from
  them and only got them through this package, add the package references yourself.
- **Dependency major versions raised** (consumers get these as minimum versions):

  | Package | 1.x | 2.0.0 |
  | --- | --- | --- |
  | Microsoft.Extensions.Logging | 9.0.9 | 11.0.1 |
  | Microsoft.Extensions.Logging.Abstractions | 9.0.9 | 11.0.1 |
  | System.Security.Cryptography.Xml | 9.0.15 | 11.0.1 |
  | System.ServiceModel.Http | 8.1.2 | 10.1.0 |
  | System.ServiceModel.Primitives (Core and Infrastructure) | 8.1.2 | 10.1.0 |

### Security

- Fixes the known high-severity advisories in `System.Security.Cryptography.Xml`
  (9.0.15 and the transitive 8.0.2 from WCF 8.1.2) and `System.Security.Cryptography.Pkcs`.
  `dotnet list package --vulnerable --include-transitive` reports no hits.

### Unchanged

- No public API changes: all classes, interfaces, method signatures and
  behaviour are the same as in 1.x.
- Infrastructure 2.0.0 still references Core 1.0.12 from NuGet.

### Repository

- CI (GitHub Actions) builds, runs the tests and fails on vulnerable NuGet packages,
  on every push/PR and every Monday. Dependabot proposes updates weekly.
- 43 new tests; all public methods are covered. Tests run on Windows, Linux and macOS
  and no longer depend on the bundled KommunA test certificate for signing.
