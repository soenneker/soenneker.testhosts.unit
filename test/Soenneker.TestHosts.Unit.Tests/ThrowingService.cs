using System;

namespace Soenneker.TestHosts.Unit.Tests;

internal sealed class ThrowingService : IDisposable
{
    public void Dispose() => throw new InvalidOperationException("Failure during cleanup");
}
