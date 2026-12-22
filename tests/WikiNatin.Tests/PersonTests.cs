using WikiNatin.Web.Features.Shared;

namespace WikiNatin.Tests;

public class PersonTests
{
    [Theory]
    [InlineData("Ana Reyes", "A")]
    [InlineData("élan", "É")]
    [InlineData("e\u0301lan", "E\u0301")]
    [InlineData("👩‍💻 Ben", "👩‍💻")]
    [InlineData("日本", "日")]
    public void Initial_is_the_first_letter_people_see(string name, string expected) =>
        Assert.Equal(expected, new Person(1, name).Initial);

    [Fact]
    public void Color_is_always_one_of_the_eight() =>
        Assert.All(Enumerable.Range(1, 20), id => Assert.InRange(new Person(id, "Ana").Color, 1, 8));
}
