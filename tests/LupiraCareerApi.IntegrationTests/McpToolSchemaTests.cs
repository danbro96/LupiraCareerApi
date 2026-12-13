using Xunit;

namespace LupiraCareerApi.IntegrationTests;

public class McpToolSchemaTests(CareerApiTestFactory f) : IntegrationTest(f)
{
    [Fact]
    public async Task Every_tool_declares_an_output_schema()
    {
        await using var mcp = await ConnectMcpAsync("anna@strivo.se");

        var tools = await mcp.ListToolsAsync();

        Assert.All(tools, t => Assert.True(t.ProtocolTool.OutputSchema is not null, $"{t.Name} declares no output schema"));
    }
}
