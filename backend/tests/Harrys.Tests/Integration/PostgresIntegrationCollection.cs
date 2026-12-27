using Xunit;

namespace Harrys.Tests.Integration;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class PostgresIntegrationGroup
{
    public const string Name = "PostgresIntegration";
}
