# Step 01: Repo files and empty solution
Milestone: 1
Features: none yet. This is step 1 of [M1](../features/m1-skeleton.md) and prepares for F-01.

## Goal
The solution builds with no warnings, the tests run, and `dotnet run` answers in the browser.

## Concepts to learn first
- **Solution and project:** a project (`.csproj`) builds one app or library. A solution (`.slnx`) groups projects so one command builds them all.
- **Project reference:** lets one project use another's code. Web uses Data, never the other way around.
- **`Directory.Build.props`:** settings that every project under the folder shares.
- **`global.json`:** which .NET SDK the repo uses. .NET 9 and 10 are both installed here, so this keeps us on 10.

## Tasks
Run everything from the repo root.

- [ ] Check the tools: `dotnet --list-sdks` shows a 10.0 version, and `docker info` shows a server version.
  - If `docker info` says "permission denied", run `sudo usermod -aG docker $USER`, then sign out and back in. Tradeoff: the `docker` group is as powerful as root on this machine. This isn't needed until the Docker Compose step.
- [ ] Create the config files:
  ```bash
  dotnet new globaljson --sdk-version 10.0.100 --roll-forward latestFeature
  dotnet new gitignore
  dotnet new editorconfig
  ```
- [ ] Add `LICENSE` with the MIT text, and a short `README.md`: the name, the tagline, one sentence on what it is, and "in early development". The full README is F-84.
- [ ] Create the solution and projects:
  ```bash
  dotnet new sln -n WikiNatin
  dotnet new web -o src/WikiNatin.Web
  dotnet new classlib -o src/WikiNatin.Data
  dotnet new xunit -o tests/WikiNatin.Tests
  dotnet new xunit -o tests/WikiNatin.IntegrationTests
  dotnet sln add src/WikiNatin.Web src/WikiNatin.Data tests/WikiNatin.Tests tests/WikiNatin.IntegrationTests
  ```
  We use `web` (empty), not `webapp`, because `webapp` brings Bootstrap and jQuery. Razor Pages is added by hand in step 02.
- [ ] Add the references:
  ```bash
  dotnet add src/WikiNatin.Web reference src/WikiNatin.Data
  dotnet add tests/WikiNatin.Tests reference src/WikiNatin.Web
  dotnet add tests/WikiNatin.IntegrationTests reference src/WikiNatin.Web
  ```
- [ ] Write `Directory.Build.props` in the repo root. Inside `<Project><PropertyGroup>`, set `TargetFramework` to `net10.0`, `Nullable` and `ImplicitUsings` to `enable`, and `TreatWarningsAsErrors` to `true`.
- [ ] Remove `TargetFramework`, `Nullable` and `ImplicitUsings` from the four `.csproj` files, so each is set in one place only.
- [ ] Delete `src/WikiNatin.Data/Class1.cs`. Keep each `UnitTest1.cs` until the first real test replaces it.

## Tests
None of our own yet, because there is no logic. The two template tests prove that both test projects run. The first real test comes in step 02: the home page returns 200 and shows the name and tagline.

## Done when
- [ ] `dotnet build` ends with 0 warnings and 0 errors.
- [ ] `dotnet test` passes in both test projects.
- [ ] `dotnet run --project src/WikiNatin.Web` shows "Hello World!" at the address it prints.
- [ ] Adding `string name = null;` to `Program.cs` makes the build fail. Remove it afterwards.
- [ ] `git status` lists no `bin/` or `obj/` folders.

## Not in this step
Razor Pages, layout, CSS, `.resx`, Content Security Policy, the Compose file, database code and CI. `WikiNatin.Ai` is created in M9.

## Notes
What I learned, what I'd change.
