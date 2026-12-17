using FluentAssertions;
using ProjectDoomsdayServer.TestSupport;

namespace ProjectDoomsdayServer.ApiTests.TestSupport;

public class FileRoutesTests
{
    [Fact]
    public void List_WithoutQueryParameters_ReturnsBaseRoute()
    {
        // Act
        var route = FileRoutes.List();

        // Assert
        route.Should().Be(FileRoutes.Base);
    }

    [Fact]
    public void List_WithSkipAndTake_ReturnsQueryString()
    {
        // Act
        var route = FileRoutes.List(skip: 5, take: 10);

        // Assert
        route.Should().Be($"{FileRoutes.Base}?skip=5&take=10");
    }
}
