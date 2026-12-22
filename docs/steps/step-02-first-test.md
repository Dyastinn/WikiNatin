# Step 02: First test
Milestone: 1
Features: none yet. This prepares for the tests of F-01 in [M1](../features/m1-skeleton.md).

## Goal
`dotnet test` starts the app and checks that the home page answers.

## Concepts to learn first
- **Solution (`.slnx`):** a list of projects, so one `dotnet build` or `dotnet test` covers all of them.
- **Project reference:** lets one project use another's code. The test project references the web app, never the other way around.
- **`Directory.Build.props`:** settings shared by every project below it.
- **xUnit:** the test tool. A method marked `[Fact]` is one test, and `Assert` checks a result.
- **`WebApplicationFactory`:** starts the real app in memory and gives the test an `HttpClient` to send it requests. No browser or port is needed.

### Example: a page test
This checks that an address that doesn't exist returns 404. It has three parts: start the app, send a request, check the answer.

```csharp
using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

public class ExampleTests
{
    [Fact]
    public async Task Missing_page_returns_404()
    {
        // Start the app in memory. Program is the web app's Program.cs.
        await using var app = new WebApplicationFactory<Program>();
        var client = app.CreateClient();

        // Send a request.
        var response = await client.GetAsync("/nothing-here");

        // Check the answer: expected value first, then the real one.
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
```

## Tasks
Run everything from the repo root.

- [ ] Create the test project and the solution:
  ```bash
  dotnet new xunit -o tests/WikiNatin.IntegrationTests
  dotnet new sln -n WikiNatin
  dotnet sln add src/WikiNatin.Web tests/WikiNatin.IntegrationTests
  ```
- [ ] Let the tests use the web app:
  ```bash
  dotnet add tests/WikiNatin.IntegrationTests reference src/WikiNatin.Web
  dotnet add tests/WikiNatin.IntegrationTests package Microsoft.AspNetCore.Mvc.Testing --version 10.0.16
  ```
- [ ] Create `Directory.Build.props` in the repo root:
  ```xml
  <Project>
    <PropertyGroup>
      <TargetFramework>net10.0</TargetFramework>
      <Nullable>enable</Nullable>
      <ImplicitUsings>enable</ImplicitUsings>
      <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    </PropertyGroup>
  </Project>
  ```
- [ ] Remove those four settings from both `.csproj` files, so each is set in one place.
- [ ] Delete `UnitTest1.cs` and create `HomePageTests.cs` in the test project.
- [ ] In `HomePageTests.cs`, write the test listed under Tests, following the example.

## Tests
- `Home_page_answers` (page test): a GET request to `/` returns status 200, and the text is "Hello World!".
  - The status to expect is `HttpStatusCode.OK`.
  - To read the text: `var text = await response.Content.ReadAsStringAsync();`

## Done when
- [ ] `dotnet build` ends with 0 warnings and 0 errors.
- [ ] `dotnet test` shows 1 passed.
- [ ] Changing the text in `Program.cs` makes the test fail. Change it back afterwards.

## Commit
```bash
git add .
git commit -m "Add first page test (step 02)"
```
