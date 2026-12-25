// <copyright file="CreationTestClientExtensions.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Integration.Tests;

using Engine.Protocol;
using UI.TUI;
using Xunit;

/// <summary>Shared TCP creation helper for integration tests.</summary>
internal static class CreationTestClientExtensions
{
    /// <summary>Submits character details, asserts the Review step, then explicitly finalizes creation.</summary>
    /// <param name="client">Connected client.</param>
    /// <param name="playerId">Creating player id.</param>
    /// <param name="name">Character name.</param>
    /// <param name="alignment">Alignment id.</param>
    /// <returns>Created character message.</returns>
    public static async Task<CharacterCreatedMessage> CompleteCreationAsync(
        this GameServerClient client,
        Guid playerId,
        string name,
        string alignment)
    {
        var review = Assert.IsType<CreationStepResponse>(await client.SendAsync(new CreationChoiceRequest
        {
            PlayerId = playerId,
            Kind = 0,
            CharacterName = name,
            Id = name,
            SecondaryId = alignment,
        }));
        Assert.Equal("Review", review.StepName);
        Assert.True(review.IsComplete);
        Assert.NotNull(review.Preview);
        Assert.True(review.Preview!.IsComplete);
        return Assert.IsType<CharacterCreatedMessage>(await client.SendAsync(new CreationFinalizeRequest
        {
            PlayerId = playerId,
        }));
    }
}
