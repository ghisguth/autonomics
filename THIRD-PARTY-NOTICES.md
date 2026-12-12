# Third-party notices

Autonomics' own code is under the MIT licence ([LICENSE](LICENSE)). It depends on the components below, each under its
own licence. Package licences were read from package metadata (NuGet nuspec, npm `package.json`); image licences from the
upstream repositories cited below the image table. Anything that could not be read says "unverified". This file summarises and is not legal advice.

## Garmin FIT SDK (not open source)
| Package | Version | Licensor | Licence |
| :-- | :-- | :-- | :-- |
| `Garmin.FIT.Sdk` (NuGet) | 21.223.0 | Garmin International | FIT Protocol License Agreement (not an SPDX licence) |

Project page: <https://developer.garmin.com/fit/overview/>.

The SDK is **not covered by this project's MIT licence**. It is not included in this repository: it is restored from
NuGet by whoever builds the project, under Garmin's terms, which ship in the package as `LICENSE.txt`. A built image or
publish folder contains `Garmin.FIT.Sdk.dll`, so the same terms apply to it. In summary, the agreement grants a
non-transferable, non-sublicensable right to use the SDK for internal purposes, forbids distributing or sublicensing
it, forbids distributing it under a licence that requires source disclosure, and treats it as confidential
information. Read the agreement in the package before redistributing anything that contains it. Distribute source
only: never publish a built container image, a publish folder or a release binary (a registry, Docker Hub, GitHub
Releases), because the FIT SDK licence forbids redistribution; whoever builds restores the package under Garmin's terms.

## Shipped NuGet packages
| Package | Version | Licence |
| :-- | :-- | :-- |
| AspNetCore.HealthChecks.Npgsql | 9.0.0 | Apache-2.0 |
| Microsoft.AspNetCore.DataProtection.EntityFrameworkCore | 11.0.0 | MIT |
| Microsoft.AspNetCore.OpenApi | 11.0.0 | MIT |
| Microsoft.AspNetCore.SpaProxy | 11.0.0 | MIT |
| Microsoft.OpenApi | 3.11.1 | MIT |
| Npgsql | 11.0.0 | PostgreSQL |
| Npgsql.EntityFrameworkCore.PostgreSQL | 11.0.0 | PostgreSQL |
| Npgsql.OpenTelemetry | 11.0.0 | PostgreSQL |
| OpenTelemetry | 1.15.3 | Apache-2.0 |
| OpenTelemetry.Exporter.OpenTelemetryProtocol | 1.15.3 | Apache-2.0 |
| OpenTelemetry.Extensions.Hosting | 1.15.3 | Apache-2.0 |
| OpenTelemetry.Instrumentation.AspNetCore | 1.15.2 | Apache-2.0 |
| OpenTelemetry.Instrumentation.Http | 1.15.1 | Apache-2.0 |
| OpenTelemetry.Instrumentation.Runtime | 1.11.0 | Apache-2.0 |
| Scalar.AspNetCore | 2.12.11 | MIT |

The .NET runtime and the `Microsoft.Extensions.*` and ASP.NET Core framework libraries are MIT.

## Shipped npm packages
The production dependency tree of the SPA has 87 packages, all with an SPDX licence.

| Licence | Packages | Names |
| :-- | :-- | :-- |
| MIT | 72 | (all others) |
| ISC | 12 | lucide-react 1.89.0, d3-array 3.2.5, internmap 2.0.3, d3-interpolate 3.0.2, d3-color 3.1.1, d3-scale 4.0.3, d3-format 3.1.3, d3-time-format 4.1.1, d3-time 3.1.1, d3-shape 3.2.1, d3-path 3.1.1, d3-timer 3.0.2 |
| BSD-3-Clause | 1 | d3-ease 3.0.2 |
| 0BSD | 1 | tslib 2.9.1 |
| MIT AND ISC AND BSD-3-Clause | 1 | victory-vendor 38.1.1 |

## Container images
| Image | Used for | Licence |
| :-- | :-- | :-- |
| `mcr.microsoft.com/dotnet/aspnet:11.0` | the app runtime | MIT (image repository and .NET); the Linux base layer carries its own package licences |
| `mcr.microsoft.com/dotnet/sdk:11.0` | building the app | MIT (image repository and .NET SDK); the Linux base layer carries its own package licences |
| `postgres:17` | the database | MIT (image repository); PostgreSQL License (PostgreSQL itself) |
| `amacneil/dbmate:2` | migrations | MIT |
| `alpine:3.21` | the compose scheduler | MIT (image repository); Alpine packages carry their own licences |

Sources, read on the public pages only (no image pulled, no container run):
- .NET images: https://raw.githubusercontent.com/dotnet/dotnet-docker/main/LICENSE (MIT). For the `aspnet` and `sdk`
  rows the .NET product licence is in the dotnet/core licence information page
  https://raw.githubusercontent.com/dotnet/core/main/license-information.md (product distributions on Linux are MIT).
- `postgres`: https://raw.githubusercontent.com/docker-library/postgres/master/LICENSE (MIT) and
  https://raw.githubusercontent.com/postgres/postgres/master/COPYRIGHT (PostgreSQL License).
- `alpine`: https://raw.githubusercontent.com/alpinelinux/docker-alpine/master/LICENSE (MIT).

## Build and test tools (not shipped)
- MIT: StyleCop.Analyzers, Microsoft.VisualStudio.Threading.Analyzers, Testcontainers, xunit.DependencyInjection, and
  most npm development tools.
- Apache-2.0: AsyncFixer, xunit.v3, `@playwright/test`, TypeScript.
- BSD-3-Clause: NSubstitute, Shouldly.
- Microsoft .NET Library licence (a file, not open source): Microsoft.Testing.Extensions.CodeCoverage.
