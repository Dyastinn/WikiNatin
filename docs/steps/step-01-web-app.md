# Step 01: Empty web app
Milestone: 1
Features: none yet. This prepares for F-01 in [M1](../features/m1-skeleton.md).

## Goal
One project that builds with no warnings and answers in the browser.

## Concepts to learn first
- **Project:** a `.csproj` file and the code beside it. It builds one app or library.
- **`Program.cs`:** where the app starts. It sets up the web server and says what to answer at each address.
- **`.gitignore`:** files Git should skip, such as the build output in `bin/` and `obj/`.

## Tasks
Run everything from the repo root (`~/Projects/WikiNatin`), not from `src/`.

- [ ] Check that `dotnet --version` starts with `10.0`.
- [ ] Create the ignore file: `dotnet new gitignore`
- [ ] Create the web app: `dotnet new web -o src/WikiNatin.Web`
  - We use `web` (empty), not `webapp`, because `webapp` brings Bootstrap and jQuery.
- [ ] In `src/WikiNatin.Web/WikiNatin.Web.csproj`, add this line inside `<PropertyGroup>`, so problems are fixed right away:
  ```xml
  <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  ```
- [ ] Read `Program.cs` and say what each line does.

## Tests
None yet: there is no logic, and the test project is created in step 02.

## Done when
- [ ] `dotnet build src/WikiNatin.Web` ends with 0 warnings and 0 errors.
- [ ] `dotnet run --project src/WikiNatin.Web` shows "Hello World!" at the address it prints.
- [ ] Adding `string name = null;` at the top of `Program.cs` makes the build fail. Remove it afterwards.
- [ ] `git status` lists no `bin/` or `obj/` folders.

## Not in this step
| Left out | Created in |
| --- | --- |
| Solution file, integration test project, shared `Directory.Build.props` | Step 02, when there is a second project |
| Razor Pages, layout, CSS | Step 03 |
| Docker files | Step 06 |
| `WikiNatin.Data` | Step 07, with the first table |
| `global.json`, `LICENSE`, short `README.md` | Step 09, with CI |
| `WikiNatin.Tests` (unit tests) | Step 11, with the first logic to unit test |
| `WikiNatin.Ai` | Step 58 |

## Notes
What I learned, what I'd change.
