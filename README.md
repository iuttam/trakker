# Trakker

Personal, single-user hybrid workout tracking web application built per [SPEC.md](SPEC.md).

## Monorepo Structure

- `api/` — ASP.NET Core 8 Web API ("Lambdalith" via `Amazon.Lambda.AspNetCoreServer.Hosting`), EF Core + Npgsql (`Neon` PostgreSQL), JWT + Google/Apple OIDC ID token validation, xUnit tests.
- `ui/` — Angular 19 SPA / PWA-ready frontend with Home workout feed, Routine Builder, Live Workout Tracker, Exercise Catalog, and Profile/Unit settings.
- `infra/` — AWS CloudFormation template provisioning S3 + CloudFront (OAC), Lambda Function URL, and GitHub Actions OIDC IAM role.
- `.github/workflows/` — CI/CD pipelines (`deploy-api.yml` and `deploy-ui.yml`).

## Local Development

### Backend (`api/`)
1. Ensure **.NET 8 SDK** and PostgreSQL (or a Neon dev branch) are available.
2. Update `api/Trakker.Api/appsettings.Development.json` with your PostgreSQL connection string.
3. Generate/apply EF Core migrations (first-time setup):
   ```bash
   cd api
   dotnet ef migrations add InitialCreate --project Trakker.Api
   dotnet ef database update --project Trakker.Api
   ```
4. Run the API & tests:
   ```bash
   dotnet test Trakker.sln
   dotnet run --project Trakker.Api
   ```

### Frontend (`ui/`)
```bash
cd ui
npm install
npm start
```
The Angular dev server proxies `/api/*` to `http://localhost:5000` (configured via `ui/proxy.conf.json`).
