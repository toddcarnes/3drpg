namespace Engine.Integration.Tests;

using Engine.Protocol;
using UI.TUI;
using Xunit;

public sealed class StealthTuiExperienceTests
{
    [Fact]
    public void HideKeyBinding_IsExplorationOnlyAndCombatPreviewStaysH()
    {
        var bindings = new KeyBindingSet();
        Assert.Equal("H", bindings.FormatKey(KeyActions.Hide));
        Assert.Equal("H", bindings.FormatKey(KeyActions.CombatPreview));

        var key = new ConsoleKeyInfo('h', ConsoleKey.H, shift: false, alt: false, control: false);
        Assert.Equal(KeyActions.Hide, bindings.MatchAction(key, KeyContext.LocalScene));
        Assert.Equal(KeyActions.CombatPreview, bindings.MatchAction(key, KeyContext.Combat));
    }

    [Fact]
    public void HelpAndOnboarding_DocumentHideAndLastKnownMarkers()
    {
        var bindings = new KeyBindingSet();
        var localHelp = string.Join('\n', TuiHelpSurface.BuildLines(TuiHelpContext.LocalScene, bindings));
        Assert.Contains("Hide: H", localHelp, StringComparison.Ordinal);
        var combatHelp = string.Join('\n', TuiHelpSurface.BuildLines(TuiHelpContext.Combat, bindings));
        Assert.Contains("Hide", combatHelp, StringComparison.Ordinal);
        var onboarding = string.Join('\n', TuiOnboardingText.BuildGameplayHintLines(bindings));
        Assert.Contains("last-known", onboarding, StringComparison.Ordinal);
    }

    [Fact]
    public void StatusSummaries_ShowHiddenAndOwnerCheckTotal()
    {
        var partyWithTotal = TuiApplication.FormatPartyStatusSummary(new GamePartyMemberSnapshotMessage
        {
            Name = "Rogue",
            IsHidden = true,
            HiddenCheckTotal = 17,
            ActiveEffects = new[]
            {
                new GameActiveEffectMessage { Id = "hidden-invisible", Name = "Invisible", ConditionId = "invisible" },
            },
        });
        Assert.Contains("Hidden (Stealth 17)", partyWithTotal, StringComparison.Ordinal);
        Assert.DoesNotContain("Invisible", partyWithTotal, StringComparison.Ordinal);

        var partyWithoutTotal = TuiApplication.FormatPartyStatusSummary(new GamePartyMemberSnapshotMessage
        {
            Name = "Rogue",
            IsHidden = true,
        });
        Assert.Contains("Hidden", partyWithoutTotal, StringComparison.Ordinal);
        Assert.DoesNotContain("Stealth", partyWithoutTotal, StringComparison.Ordinal);

        var combatant = TuiApplication.FormatCombatantStatusSummary(new GameCombatantSnapshotMessage
        {
            Name = "Rogue",
            IsHidden = true,
            HiddenCheckTotal = 19,
        });
        Assert.Contains("Hidden (Stealth 19)", combatant, StringComparison.Ordinal);
    }

    [Fact]
    public void LastKnownMarkers_AppearOnlyForUnseenCreaturesAndClearOnRevealOrSceneChange()
    {
        var gameId = Guid.NewGuid();
        var enemyId = Guid.NewGuid();
        var playerId = Guid.NewGuid();
        var memory = new LocalSceneVisibilityMemory();
        var visible = Snapshot(gameId, "scene-a", playerId, enemyId, enemyX: 2, enemyY: 1, includeEnemy: true);
        Assert.Empty(memory.Update(visible));

        var hidden = Snapshot(gameId, "scene-a", playerId, enemyId, enemyX: 2, enemyY: 1, includeEnemy: false);
        var markers = memory.Update(hidden);
        var marker = Assert.Single(markers);
        Assert.Equal(enemyId, marker.CreatureId);
        Assert.Equal(2, marker.X);
        Assert.Equal(1, marker.Y);
        var view = LocalScenePresenter.BuildSliceView(hidden, markers);
        Assert.Equal('?', view.Grid[1][2]);
        Assert.Equal('@', view.Grid[0][0]);

        var revealed = Snapshot(gameId, "scene-a", playerId, enemyId, enemyX: 3, enemyY: 2, includeEnemy: true);
        Assert.Empty(memory.Update(revealed));
        var revealedView = LocalScenePresenter.BuildSliceView(revealed, Array.Empty<LastKnownMarker>());
        Assert.Equal('a', revealedView.Grid[2][3]);

        var hiddenAgain = Snapshot(gameId, "scene-a", playerId, enemyId, enemyX: 3, enemyY: 2, includeEnemy: false);
        Assert.Single(memory.Update(hiddenAgain));
        var changedScene = Snapshot(gameId, "scene-b", playerId, enemyId, enemyX: 3, enemyY: 2, includeEnemy: false);
        Assert.Empty(memory.Update(changedScene));
    }

    private static GameSnapshotResponse Snapshot(
        Guid gameId,
        string sceneId,
        Guid playerId,
        Guid enemyId,
        int enemyX,
        int enemyY,
        bool includeEnemy)
    {
        var combatants = new List<GameCombatantSnapshotMessage>
        {
            new()
            {
                Id = playerId,
                Name = "Hero",
                Team = "party",
                IsPlayerCharacter = true,
                Hp = 12,
                MaxHp = 12,
                X = 0,
                Y = 0,
                Z = 0,
                IsCurrentTurn = true,
            },
        };
        if (includeEnemy)
        {
            combatants.Add(new GameCombatantSnapshotMessage
            {
                Id = enemyId,
                Name = "Goblin",
                Team = "monsters",
                Hp = 7,
                MaxHp = 7,
                X = enemyX,
                Y = enemyY,
                Z = 0,
            });
        }

        return new GameSnapshotResponse
        {
            GameId = gameId,
            SceneId = sceneId,
            SceneName = "Test Scene",
            ViewMode = GameViewMode.LocalScene,
            InCombat = true,
            Width = 5,
            Height = 4,
            ActiveZ = 0,
            TerrainRows = new[] { ".....", ".....", ".....", "....." },
            TerrainCodes = new[] { ".....", ".....", ".....", "....." },
            ActiveParty = new[]
            {
                new GamePartyMemberSnapshotMessage
                {
                    CharacterId = playerId,
                    Name = "Hero",
                    X = 0,
                    Y = 0,
                    Z = 0,
                    CurrentHp = 12,
                    MaxHp = 12,
                },
            },
            Combat = new GameCombatSnapshotMessage
            {
                CombatId = Guid.NewGuid(),
                Round = 1,
                CurrentActorId = playerId,
                Combatants = combatants.ToArray(),
            },
        };
    }
}
