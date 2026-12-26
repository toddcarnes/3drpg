// <copyright file="TestClient.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Integration.Tests;

using UI.TUI;

/// <summary>Shared client factory for integration tests with a CI-safe request timeout.</summary>
internal static class TestClient
{
    /// <summary>Gets the request timeout used by integration-test clients.</summary>
    public static TimeSpan RequestTimeout { get; } = TimeSpan.FromSeconds(60);

    /// <summary>Creates a TCP client configured with the integration-test request timeout; ConnectAsync performs the protocol handshake automatically.</summary>
    /// <returns>Connected-ready client instance.</returns>
    public static GameServerClient Create() => new(RequestTimeout);
}
