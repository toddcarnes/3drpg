// <copyright file="CombatRules.Actions.cs" company="toddcarnes">
// Copyright (c) toddcarnes. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Engine.Core.Rules;

using Engine.Core.Abstractions;
using Engine.Core.Content;
using Engine.Core.Domain;

/// <summary>
/// Combat actions, reactions, opportunity attacks, readied actions, and area/multi-target spell resolution (ADR 0009/0010/0029).
/// </summary>
public static partial class CombatRules
{
    private sealed record SpellTargetingPlan(
        List<Guid> TargetIds,
        GridPosition? Origin,
        bool IsAreaOrMulti,
        string? Error);

    private sealed record ReadyTriggerMatch(Guid ReactorId, Guid SubjectId);

    private sealed record TriggerOccurrence(
        CombatTriggerKind Kind,
        Guid SubjectId,
        CombatAttackOutcome Outcome = CombatAttackOutcome.Any,
        string? ConditionId = null);

    private sealed record SuspendedStepExecution(
        CombatState State,
        RngState Rng,
        List<CombatEvent> Events);

    private static CombatResult ResolveReactionResponse(
        CombatState state,
        CombatAction action,
        CombatContext context,
        RngState rng)
    {
        if (action.Kind != CombatActionKind.ReactionResponse)
        {
            return Fail(state, rng, "Combat is awaiting a reaction response.");
        }

        if (state.PendingReactions.Count == 0)
        {
            return Fail(state, rng, "No pending reaction window.");
        }

        var originalState = state;
        var originalRng = rng;
        var top = state.PendingReactions[^1];
        if (top.ReactorId is not { } reactorId)
        {
            return Fail(state, rng, "Pending reaction window is not awaiting a response.");
        }

        if (action.ActorId != reactorId)
        {
            return Fail(state, rng, "It is not this combatant's reaction.");
        }

        if (action.PendingReactionId is { } pendingId && pendingId != top.Id)
        {
            return Fail(state, rng, "Pending reaction window is no longer active.");
        }

        if (!state.Combatants.TryGetValue(reactorId, out var reactor))
        {
            return Fail(state, rng, "Reacting combatant was not found.");
        }

        var events = new List<CombatEvent>();
        if (!action.AcceptReaction)
        {
            state = ReplaceTopFrame(state, top with { ReactorId = null });
            events.Add(new CombatEvent(
                "reaction_passed",
                reactorId,
                top.TriggerSubjectId,
                null,
                top.Kind == PendingReactionKind.OpportunityAttack ? "opportunity_attack" : "readied_action"));
            return ContinuePendingReactions(state, rng, events, context);
        }

        if (top.Kind == PendingReactionKind.OpportunityAttack)
        {
            if (!state.Combatants.TryGetValue(top.TriggerSubjectId, out var subject) ||
                subject.IsDead ||
                subject.Hp <= 0 ||
                IsIncapacitated(subject, context.Content))
            {
                return Fail(originalState, originalRng, "Opportunity attack target is no longer available.");
            }

            state = ReplaceTopFrame(state, top with { ReactorId = null });
            var beforeAttack = state;
            var attack = ResolveAttack(
                state,
                reactor,
                new CombatAction(CombatActionKind.Attack, reactorId, TargetId: top.TriggerSubjectId),
                context,
                rng,
                consumeAction: false,
                meleeOnly: true);
            if (!attack.Success)
            {
                return Fail(originalState, originalRng, attack.Error ?? "Opportunity attack failed.");
            }

            rng = attack.Rng;
            state = attack.State;
            var attackEvents = new List<CombatEvent>(attack.Events ?? Array.Empty<CombatEvent>())
            {
                new("reaction_used", reactorId, top.TriggerSubjectId, null, "opportunity_attack"),
            };
            events.AddRange(attackEvents);
            var afterAttack = OpenReadyWindowsAfterResolution(
                beforeAttack,
                new CombatResult(state, rng, true, null, attackEvents),
                context);
            state = afterAttack.State;
            rng = afterAttack.Rng;
            events.AddRange(afterAttack.Events?.Skip(attackEvents.Count) ?? Array.Empty<CombatEvent>());
            if (state.TopPendingReaction is not null)
            {
                return new CombatResult(state, rng, true, null, events);
            }

            return ContinuePendingReactions(state, rng, events, context);
        }

        if (top.Kind == PendingReactionKind.ReadiedAction)
        {
            if (reactor.ReadiedAction is not { } readied)
            {
                state = ReplaceTopFrame(state, top with { ReactorId = null });
                events.Add(new CombatEvent("reaction_passed", reactorId, top.TriggerSubjectId, null, "readied_action"));
                return ContinuePendingReactions(state, rng, events, context);
            }

            if (!state.Allowances.TryGetValue(reactorId, out var allowances) || allowances.Reactions < 1)
            {
                return Fail(originalState, originalRng, "No Reaction remaining.");
            }

            if (readied.Payload.Kind == CombatActionKind.CastSpell &&
                reactor.Character is not null &&
                !string.Equals(reactor.Character.Spellcasting.ActiveConcentrationSpellId, readied.Payload.SpellId, StringComparison.OrdinalIgnoreCase))
            {
                state = ReplaceTopFrame(state, top with { ReactorId = null });
                state = ReplaceCombatant(state, reactor with { ReadiedAction = null });
                events.Add(new CombatEvent("reaction_passed", reactorId, top.TriggerSubjectId, null, "readied_spell_lost"));
                return ContinuePendingReactions(state, rng, events, context);
            }

            state = ReplaceTopFrame(state, top with { ReactorId = null });
            state = ReplaceCombatant(state, reactor with { ReadiedAction = null });
            var beforePayload = state;
            var payloadResult = ResolveReadiedPayload(state, reactorId, readied, top, context, rng);
            if (!payloadResult.Success)
            {
                return Fail(originalState, originalRng, payloadResult.Error ?? "Readied action failed.");
            }

            rng = payloadResult.Rng;
            state = payloadResult.State;
            var payloadEvents = new List<CombatEvent>(payloadResult.Events ?? Array.Empty<CombatEvent>())
            {
                new("reaction_used", reactorId, top.TriggerSubjectId, null, "readied_action"),
            };
            events.AddRange(payloadEvents);
            if (state.TopPendingReaction is not null)
            {
                return new CombatResult(state, rng, true, null, events);
            }

            var afterPayload = OpenReadyWindowsAfterResolution(
                beforePayload,
                new CombatResult(state, rng, true, null, payloadEvents),
                context);
            state = afterPayload.State;
            rng = afterPayload.Rng;
            events.AddRange(afterPayload.Events?.Skip(payloadEvents.Count) ?? Array.Empty<CombatEvent>());
            if (state.TopPendingReaction is not null)
            {
                return new CombatResult(state, rng, true, null, events);
            }

            return ContinuePendingReactions(state, rng, events, context);
        }

        return Fail(state, rng, "Unsupported pending reaction kind.");
    }

    private static CombatResult ContinuePendingReactions(
        CombatState state,
        RngState rng,
        List<CombatEvent> events,
        CombatContext context)
    {
        for (var guard = 0; guard < 256; guard++)
        {
            state = CheckCombatEnd(state);
            if (state.Phase == CombatPhase.Ended)
            {
                return new CombatResult(state with { PendingReactions = Array.Empty<PendingReaction>() }, rng, true, null, events);
            }

            if (state.PendingReactions.Count == 0)
            {
                state = CheckCombatEnd(state with { Phase = CombatPhase.Active });
                return new CombatResult(state, rng, true, null, events);
            }

            var top = state.PendingReactions[^1];
            if (top.ReactorId is { } reactorId)
            {
                if (!IsReactionReactorEligible(state, top, context))
                {
                    state = ReplaceTopFrame(state, top with { ReactorId = null });
                    events.Add(new CombatEvent(
                        "reaction_auto_passed",
                        reactorId,
                        top.TriggerSubjectId,
                        null,
                        top.Kind == PendingReactionKind.OpportunityAttack ? "opportunity_attack" : "readied_action"));
                    continue;
                }

                state = state with { Phase = CombatPhase.AwaitingReaction };
                return new CombatResult(state, rng, true, null, events);
            }

            if (top.RemainingReactorIds.Count > 0)
            {
                if (top.Kind == PendingReactionKind.OpportunityAttack &&
                    (!state.Combatants.TryGetValue(top.TriggerSubjectId, out var subject) ||
                     subject.IsDead ||
                     subject.Hp <= 0 ||
                     IsIncapacitated(subject, context.Content)))
                {
                    state = ReplaceTopFrame(state, top with { RemainingReactorIds = Array.Empty<Guid>() });
                    continue;
                }

                var next = top.RemainingReactorIds[0];
                var rest = top.RemainingReactorIds.Skip(1).ToArray();
                state = ReplaceTopFrame(state, top with { ReactorId = next, RemainingReactorIds = rest });
                continue;
            }

            var stack = state.PendingReactions.Take(state.PendingReactions.Count - 1).ToArray();
            state = state with
            {
                PendingReactions = stack,
                Phase = stack.Length == 0 ? CombatPhase.Active : CombatPhase.AwaitingReaction,
            };
            if (top.SuspendedStep is { } step)
            {
                var execution = ExecuteSuspendedStep(state, step, context, rng);
                state = execution.State;
                rng = execution.Rng;
                events.AddRange(execution.Events);
                if (state.TopPendingReaction is not null)
                {
                    return new CombatResult(state, rng, true, null, events);
                }
            }
        }

        return Fail(state, rng, "Reaction resolution exceeded safety limit.");
    }

    private static bool IsReactionReactorEligible(CombatState state, PendingReaction frame, CombatContext context)
    {
        if (frame.ReactorId is not { } reactorId ||
            !state.Combatants.TryGetValue(reactorId, out var reactor))
        {
            return false;
        }

        if (reactor.IsDead ||
            reactor.Hp <= 0 ||
            reactor.IsStable ||
            IsIncapacitated(reactor, context.Content))
        {
            return false;
        }

        if (!state.Allowances.TryGetValue(reactorId, out var allowances) || allowances.Reactions < 1)
        {
            return false;
        }

        if (frame.Kind == PendingReactionKind.ReadiedAction)
        {
            if (reactor.ReadiedAction is not { } readied)
            {
                return false;
            }

            if (readied.Payload.Kind == CombatActionKind.CastSpell &&
                reactor.Character is not null &&
                !string.Equals(reactor.Character.Spellcasting.ActiveConcentrationSpellId, readied.Payload.SpellId, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        if (frame.Kind == PendingReactionKind.OpportunityAttack)
        {
            if (!state.Combatants.TryGetValue(frame.TriggerSubjectId, out var subject) ||
                subject.IsDead ||
                subject.Hp <= 0 ||
                IsIncapacitated(subject, context.Content))
            {
                return false;
            }

            if (!CanSeeCombatant(reactor, subject, context))
            {
                return false;
            }
        }

        return true;
    }

    private static SuspendedStepExecution ExecuteSuspendedStep(
        CombatState state,
        SuspendedCombatStep step,
        CombatContext context,
        RngState rng)
    {
        var events = new List<CombatEvent>();
        if (!state.Combatants.TryGetValue(step.ActorId, out var actor))
        {
            return new SuspendedStepExecution(state, rng, events);
        }

        if (step.Kind == SuspendedStepKind.CompleteMove)
        {
            if (step.Destination is not { } destination)
            {
                return new SuspendedStepExecution(state, rng, events);
            }

            var before = state;
            state = CompleteMoveStep(state, step.ActorId, destination, step.CostFeet, context.Content, events);
            var after = OpenReadyWindowsAfterResolution(
                before,
                new CombatResult(state, rng, true, null, events),
                context);
            return new SuspendedStepExecution(after.State, after.Rng, after.Events?.ToList() ?? events);
        }

        if (step.Kind == SuspendedStepKind.ReadiedMove && step.Path is { } path)
        {
            if (step.StepIndex >= path.Count)
            {
                return new SuspendedStepExecution(state, rng, events);
            }

            if (actor.IsDead || actor.Hp <= 0 || IsIncapacitated(actor, context.Content))
            {
                events.Add(new CombatEvent("move_cancelled", step.ActorId));
                return new SuspendedStepExecution(state, rng, events);
            }

            var nextCell = path[step.StepIndex];
            var terrainError = ValidateMoveDestination(state, actor, nextCell, context);
            if (terrainError is not null)
            {
                events.Add(new CombatEvent("move_cancelled", step.ActorId, null, null, terrainError));
                return new SuspendedStepExecution(state, rng, events);
            }

            if (!step.OaChecked)
            {
                var reactors = FindOpportunityAttackReactors(state, step.ActorId, actor.Position, nextCell, context);
                if (reactors.Count > 0)
                {
                    var oaFrame = new PendingReaction(
                        Guid.NewGuid(),
                        PendingReactionKind.OpportunityAttack,
                        $"Opportunity attack against {actor.Name}",
                        step.ActorId,
                        reactors[0],
                        reactors.Skip(1).ToArray(),
                        step with { OaChecked = true });
                    state = state with
                    {
                        Phase = CombatPhase.AwaitingReaction,
                        PendingReactions = state.PendingReactions.Append(oaFrame).ToArray(),
                    };
                    events.Add(new CombatEvent("reaction_requested", reactors[0], step.ActorId, null, "opportunity_attack"));
                    return new SuspendedStepExecution(state, rng, events);
                }
            }

            var stepCost = ComputeStepCost(nextCell, context.Scene);
            if (stepCost > step.BudgetFeet)
            {
                events.Add(new CombatEvent("move_cancelled", step.ActorId, null, null, "Insufficient readied movement remaining."));
                return new SuspendedStepExecution(state, rng, events);
            }

            var beforeMove = state;
            state = ReplaceCombatant(state, actor with { Position = nextCell, IsDisengaged = false });
            events.Add(new CombatEvent("moved", step.ActorId, null, stepCost, $"({nextCell.X},{nextCell.Y})"));

            var nextStep = step.StepIndex + 1 < path.Count
                ? new SuspendedCombatStep(
                    SuspendedStepKind.ReadiedMove,
                    step.ActorId,
                    Path: path,
                    StepIndex: step.StepIndex + 1,
                    BudgetFeet: step.BudgetFeet - stepCost,
                    OaChecked: false)
                : null;
            if (nextStep is not null)
            {
                var continuation = new PendingReaction(
                    Guid.NewGuid(),
                    PendingReactionKind.ReadiedAction,
                    "Readied movement continuation",
                    step.ActorId,
                    ReactorId: null,
                    Array.Empty<Guid>(),
                    nextStep);
                state = state with
                {
                    PendingReactions = state.PendingReactions.Append(continuation).ToArray(),
                };
            }

            var after = OpenReadyWindowsAfterResolution(
                beforeMove,
                new CombatResult(state, rng, true, null, events),
                context);
            return new SuspendedStepExecution(after.State, after.Rng, after.Events?.ToList() ?? events);
        }

        return new SuspendedStepExecution(state, rng, events);
    }

    private static CombatResult OpenReadyWindowsAfterResolution(
        CombatState previousState,
        CombatResult result,
        CombatContext context)
    {
        if (!result.Success || result.State.Phase == CombatPhase.Ended)
        {
            return result;
        }

        var matches = CollectReadyTriggerReactions(previousState, result.State, result.Events ?? Array.Empty<CombatEvent>(), context);
        if (matches.Count == 0)
        {
            return result;
        }

        var first = matches[0];
        var frame = new PendingReaction(
            Guid.NewGuid(),
            PendingReactionKind.ReadiedAction,
            "Readied action triggered",
            first.SubjectId,
            first.ReactorId,
            matches.Skip(1).Select(match => match.ReactorId).ToArray());
        var state = result.State with
        {
            Phase = CombatPhase.AwaitingReaction,
            PendingReactions = result.State.PendingReactions.Append(frame).ToArray(),
        };
        var events = (result.Events ?? Array.Empty<CombatEvent>())
            .Append(new CombatEvent("reaction_requested", first.ReactorId, first.SubjectId, null, "readied_action"))
            .ToArray();
        return new CombatResult(state, result.Rng, true, null, events);
    }

    private static List<ReadyTriggerMatch> CollectReadyTriggerReactions(
        CombatState previousState,
        CombatState newState,
        IReadOnlyList<CombatEvent> events,
        CombatContext context)
    {
        var occurrences = BuildTriggerOccurrences(previousState, newState, events);
        var matches = new List<ReadyTriggerMatch>();
        foreach (var reactor in newState.Combatants.Values)
        {
            if (reactor.ReadiedAction is not { } readied ||
                reactor.IsDead ||
                reactor.Hp <= 0 ||
                reactor.IsStable ||
                IsIncapacitated(reactor, context.Content))
            {
                continue;
            }

            if (!newState.Allowances.TryGetValue(reactor.Id, out var allowances) || allowances.Reactions < 1)
            {
                continue;
            }

            if (readied.Payload.Kind == CombatActionKind.CastSpell &&
                reactor.Character is not null &&
                !string.Equals(reactor.Character.Spellcasting.ActiveConcentrationSpellId, readied.Payload.SpellId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (TryMatchReadiedTrigger(readied.Trigger, reactor, previousState, newState, occurrences, context.Content, out var subjectId))
            {
                matches.Add(new ReadyTriggerMatch(reactor.Id, subjectId));
            }
        }

        var order = OrderByInitiative(newState, matches.Select(match => match.ReactorId));
        var ordered = new List<ReadyTriggerMatch>();
        foreach (var id in order)
        {
            ordered.Add(matches.First(match => match.ReactorId == id));
        }

        return ordered;
    }

    private static List<TriggerOccurrence> BuildTriggerOccurrences(
        CombatState previousState,
        CombatState newState,
        IReadOnlyList<CombatEvent> events)
    {
        var occurrences = new List<TriggerOccurrence>();
        foreach (var ev in events)
        {
            switch (ev.Kind)
            {
                case "attack_roll":
                case "spell_attack_roll":
                    if (ev.TargetId is { } attackTarget)
                    {
                        var outcome = ev.Message switch
                        {
                            "critical" => CombatAttackOutcome.Critical,
                            "hit" => CombatAttackOutcome.Hit,
                            "miss" => CombatAttackOutcome.Miss,
                            _ => CombatAttackOutcome.Any,
                        };
                        occurrences.Add(new TriggerOccurrence(CombatTriggerKind.Attacked, attackTarget, outcome));
                    }

                    break;
                case "damage":
                    if (ev.TargetId is { } damagedTarget)
                    {
                        occurrences.Add(new TriggerOccurrence(CombatTriggerKind.Damaged, damagedTarget));
                    }

                    break;
                case "spell_cast":
                    if (ev.ActorId is { } casterId)
                    {
                        occurrences.Add(new TriggerOccurrence(CombatTriggerKind.SpellCast, casterId));
                    }

                    break;
                case "condition_applied":
                    if (ev.TargetId is { } conditionedTarget)
                    {
                        occurrences.Add(new TriggerOccurrence(CombatTriggerKind.ConditionApplied, conditionedTarget, ConditionId: ev.Message));
                    }

                    break;
                case "turn_started":
                    if (ev.ActorId is { } turnStarter)
                    {
                        occurrences.Add(new TriggerOccurrence(CombatTriggerKind.TurnStarted, turnStarter));
                    }

                    break;
                case "turn_ended":
                    if (ev.ActorId is { } turnEnder)
                    {
                        occurrences.Add(new TriggerOccurrence(CombatTriggerKind.TurnEnded, turnEnder));
                    }

                    break;
            }
        }

        foreach (var combatant in newState.Combatants.Values)
        {
            if (!previousState.Combatants.TryGetValue(combatant.Id, out var previous))
            {
                continue;
            }

            if (!previous.IsDead && previous.Hp > 0 && (combatant.IsDead || combatant.Hp <= 0))
            {
                occurrences.Add(new TriggerOccurrence(CombatTriggerKind.Dropped, combatant.Id));
            }
        }

        return occurrences;
    }

    private static bool TryMatchReadiedTrigger(
        TriggerSpec trigger,
        CombatantState reactor,
        CombatState previousState,
        CombatState newState,
        IReadOnlyList<TriggerOccurrence> occurrences,
        GameContent content,
        out Guid subjectId)
    {
        subjectId = Guid.Empty;
        if (trigger.Kind is CombatTriggerKind.EnteredRange or CombatTriggerKind.LeftRange)
        {
            var rangeFeet = Math.Max(5, trigger.RangeFeet ?? 5);
            foreach (var combatant in newState.Combatants.Values)
            {
                if (!previousState.Combatants.TryGetValue(combatant.Id, out var previous) ||
                    previous.Position == combatant.Position)
                {
                    continue;
                }

                if (!MatchesTriggerSubject(trigger, reactor, combatant.Id, newState))
                {
                    continue;
                }

                var before = GridDistanceFeet(reactor.Position, previous.Position);
                var after = GridDistanceFeet(reactor.Position, combatant.Position);
                var matched = trigger.Kind == CombatTriggerKind.EnteredRange
                    ? before > rangeFeet && after <= rangeFeet
                    : before <= rangeFeet && after > rangeFeet;
                if (matched)
                {
                    subjectId = combatant.Id;
                    return true;
                }
            }

            return false;
        }

        foreach (var occurrence in occurrences)
        {
            if (occurrence.Kind != trigger.Kind)
            {
                continue;
            }

            if (!MatchesTriggerSubject(trigger, reactor, occurrence.SubjectId, newState))
            {
                continue;
            }

            if (trigger.Kind == CombatTriggerKind.Attacked &&
                trigger.AttackOutcome != CombatAttackOutcome.Any &&
                occurrence.Outcome != trigger.AttackOutcome)
            {
                continue;
            }

            if (trigger.Kind == CombatTriggerKind.ConditionApplied &&
                !string.IsNullOrWhiteSpace(trigger.ConditionId) &&
                !string.Equals(trigger.ConditionId, occurrence.ConditionId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            subjectId = occurrence.SubjectId;
            return true;
        }

        return false;
    }

    private static bool MatchesTriggerSubject(
        TriggerSpec trigger,
        CombatantState reactor,
        Guid candidateId,
        CombatState state)
    {
        if (!state.Combatants.TryGetValue(candidateId, out var candidate))
        {
            return false;
        }

        return trigger.Subject switch
        {
            CombatTriggerSubject.Any => true,
            CombatTriggerSubject.Self => candidateId == reactor.Id,
            CombatTriggerSubject.Ally => candidateId != reactor.Id && string.Equals(candidate.Team, reactor.Team, StringComparison.OrdinalIgnoreCase),
            CombatTriggerSubject.Hostile => !string.Equals(candidate.Team, reactor.Team, StringComparison.OrdinalIgnoreCase),
            CombatTriggerSubject.Specific => trigger.SubjectId == candidateId,
            _ => false,
        };
    }

    private static CombatResult ResolveReady(
        CombatState state,
        CombatantState actor,
        CombatAction action,
        CombatContext context,
        RngState rng)
    {
        if (action.Trigger is not { } trigger || action.ReadiedPayload is not { } payload)
        {
            return Fail(state, rng, "Ready requires a trigger and payload.");
        }

        var triggerError = ValidateTriggerSpec(state, trigger, context.Content);
        if (triggerError is not null)
        {
            return Fail(state, rng, triggerError);
        }

        if (actor.ReadiedAction is not null)
        {
            return Fail(state, rng, "Already have a readied action.");
        }

        if (!state.Allowances.TryGetValue(actor.Id, out var allowances) || allowances.Actions < 1)
        {
            return Fail(state, rng, "No Action remaining.");
        }

        if (allowances.Reactions < 1)
        {
            return Fail(state, rng, "No Reaction remaining.");
        }

        var payloadAllowed = payload.Kind == CombatActionKind.Attack ||
            payload.Kind == CombatActionKind.Grapple ||
            payload.Kind == CombatActionKind.Shove ||
            payload.Kind == CombatActionKind.Help ||
            payload.Kind == CombatActionKind.CastSpell ||
            payload.Kind == CombatActionKind.Move ||
            payload.Kind == CombatActionKind.Search ||
            payload.Kind == CombatActionKind.Study ||
            payload.Kind == CombatActionKind.Utilize;
        if (!payloadAllowed)
        {
            return Fail(state, rng, $"Unsupported readied payload '{payload.Kind}'.");
        }

        var events = new List<CombatEvent>();
        if (payload.Kind == CombatActionKind.CastSpell)
        {
            return ResolveReadySpell(state, actor, trigger, payload, action, context, rng, allowances);
        }

        var payloadError = ValidateReadiedPayload(state, actor, payload, context);
        if (payloadError is not null)
        {
            return Fail(state, rng, payloadError);
        }

        state = WithAllowances(state, actor.Id, allowances with { Actions = allowances.Actions - 1 });
        state = ReplaceCombatant(state, actor with { ReadiedAction = new ReadiedAction(trigger, payload) });
        events.Add(new CombatEvent("ready", actor.Id, payload.TargetId, null, DescribeTrigger(trigger)));
        return new CombatResult(state, rng, true, null, events);
    }

    private static CombatResult ResolveReadySpell(
        CombatState state,
        CombatantState actor,
        TriggerSpec trigger,
        ReadiedPayload payload,
        CombatAction action,
        CombatContext context,
        RngState rng,
        CombatantAllowances allowances)
    {
        if (actor.Character is null || string.IsNullOrWhiteSpace(payload.SpellId))
        {
            return Fail(state, rng, "Ready spell requires a caster and spell id.");
        }

        var content = context.Content;
        if (!content.Spells.TryGetValue(payload.SpellId, out var spell))
        {
            return Fail(state, rng, $"Unknown spell '{payload.SpellId}'.");
        }

        if (spell.CastingTime.Type != ActionType.Action)
        {
            return Fail(state, rng, "Only spells with a casting time of one Action can be readied.");
        }

        var plan = BuildSpellTargetingPlan(
            state,
            actor,
            spell,
            payload.TargetId,
            payload.TargetIds,
            payload.Origin,
            context,
            allowDefaultTriggerTarget: true);
        if (plan.Error is not null)
        {
            return Fail(state, rng, plan.Error);
        }

        var freeHands = InventoryRules.GetFreeHands(actor.Character.Inventory, content.Items);
        var hasFocus = InventoryRules.HasSpellFocusOrComponentPouch(actor.Character.Inventory, content.Items);
        var environment = new SpellCastEnvironment(InCombat: true, FreeHands: freeHands, HasSpellFocus: hasFocus, BonusActionSpellCastThisTurn: actor.CastBonusActionSpellThisTurn);
        SpellCastSource? source = payload.SpellSource ?? action.SpellSource;
        if (source is null)
        {
            var options = SpellRules.GetCastOptions(actor.Character, content, spell.Id, environment);
            if (!options.CanCast)
            {
                return Fail(state, rng, options.Errors.FirstOrDefault() ?? "Cannot cast spell.");
            }

            source = options.Options.FirstOrDefault(o => spell.Level == 0 || o.Source.Kind == SpellCastSourceKind.SpellSlot)?.Source ?? options.Options[0].Source;
        }

        SpellCastResult cast;
        try
        {
            cast = SpellRules.CastSpell(actor.Character, content, spell.Id, source, environment);
        }
        catch (InvalidOperationException ex)
        {
            return Fail(state, rng, ex.Message);
        }

        state = WithAllowances(state, actor.Id, allowances with { Actions = allowances.Actions - 1 });
        var updatedActor = actor with { Character = cast.Character };
        var events = new List<CombatEvent>
        {
            new("ready", actor.Id, null, cast.EffectiveSlotLevel, $"{spell.Name} ({DescribeTrigger(trigger)})"),
        };
        if (cast.StartedConcentration)
        {
            events.Add(new CombatEvent("concentration_started", actor.Id, null, null, spell.Id));
        }

        if (cast.EndedConcentrationSpellId is not null)
        {
            events.Add(new CombatEvent("concentration_ended", actor.Id, null, null, cast.EndedConcentrationSpellId));
        }
        else if (!cast.StartedConcentration)
        {
            var (endedCharacter, endedSpellId) = SpellRules.EndConcentration(updatedActor.Character!);
            if (endedSpellId is not null)
            {
                events.Add(new CombatEvent("concentration_ended", actor.Id, null, null, endedSpellId));
                updatedActor = updatedActor with { Character = endedCharacter };
            }

            var holdingDuration = new EffectDuration(
                Engine.Core.Domain.DurationType.Rounds,
                1,
                DurationBoundary.StartOfTurn,
                RequiresConcentration: true);
            updatedActor = updatedActor with
            {
                Character = updatedActor.Character! with
                {
                    Spellcasting = updatedActor.Character!.Spellcasting with
                    {
                        ActiveConcentrationSpellId = spell.Id,
                        ActiveConcentrationDuration = holdingDuration,
                    },
                },
            };
        }

        var storedPayload = payload with { SpellSource = cast.Source };
        updatedActor = updatedActor with
        {
            ReadiedAction = new ReadiedAction(trigger, storedPayload, cast.EffectiveSlotLevel),
        };
        state = ReplaceCombatant(state, updatedActor);
        return new CombatResult(state, rng, true, null, events);
    }

    private static string? ValidateTriggerSpec(CombatState state, TriggerSpec trigger, GameContent content)
    {
        if (!Enum.IsDefined(trigger.Kind))
        {
            return $"Unknown trigger kind '{trigger.Kind}'.";
        }

        if (trigger.Subject == CombatTriggerSubject.Specific &&
            (trigger.SubjectId is null || !state.Combatants.ContainsKey(trigger.SubjectId.Value)))
        {
            return "Specific trigger subject was not found.";
        }

        if (trigger.Kind is CombatTriggerKind.EnteredRange or CombatTriggerKind.LeftRange &&
            (trigger.RangeFeet is null || trigger.RangeFeet <= 0))
        {
            return "Entered/left range triggers require a positive range in feet.";
        }

        if (trigger.Kind == CombatTriggerKind.ConditionApplied &&
            !string.IsNullOrWhiteSpace(trigger.ConditionId) &&
            !content.Conditions.ContainsKey(trigger.ConditionId))
        {
            return $"Unknown condition '{trigger.ConditionId}'.";
        }

        return null;
    }

    private static string? ValidateReadiedPayload(
        CombatState state,
        CombatantState actor,
        ReadiedPayload payload,
        CombatContext context)
    {
        switch (payload.Kind)
        {
            case CombatActionKind.Move:
                if (payload.Destination is not { } destination)
                {
                    return "Readied movement requires a destination.";
                }

                if (destination == actor.Position)
                {
                    return "Readied movement destination is the current position.";
                }

                var pathError = ValidateReadiedMovePath(state, actor, destination, context, out _);
                return pathError;
            case CombatActionKind.Attack:
            case CombatActionKind.Grapple:
            case CombatActionKind.Shove:
            case CombatActionKind.Help:
            case CombatActionKind.Study:
                if (payload.TargetId is { } targetId && !state.Combatants.ContainsKey(targetId))
                {
                    return "Readied target was not found.";
                }

                return null;
            case CombatActionKind.Search:
                if (!string.IsNullOrWhiteSpace(payload.SkillId) &&
                    !IsAllowedSearchSkill(payload.SkillId, context.Content))
                {
                    return "Search requires Insight, Medicine, Perception, or Survival.";
                }

                return null;
            case CombatActionKind.Utilize:
                if (string.IsNullOrWhiteSpace(payload.ObjectId))
                {
                    return "Readied Utilize requires an object id.";
                }

                return null;
            default:
                return null;
        }
    }

    private static string DescribeTrigger(TriggerSpec trigger)
    {
        var subject = trigger.Subject switch
        {
            CombatTriggerSubject.Self => "self",
            CombatTriggerSubject.Ally => "ally",
            CombatTriggerSubject.Hostile => "hostile",
            CombatTriggerSubject.Specific => trigger.SubjectId?.ToString() ?? "creature",
            _ => "any creature",
        };
        return trigger.Kind switch
        {
            CombatTriggerKind.EnteredRange => $"{subject} enters {trigger.RangeFeet} ft",
            CombatTriggerKind.LeftRange => $"{subject} leaves {trigger.RangeFeet} ft",
            CombatTriggerKind.Attacked => $"{subject} is attacked",
            CombatTriggerKind.Damaged => $"{subject} takes damage",
            CombatTriggerKind.SpellCast => $"{subject} casts a spell",
            CombatTriggerKind.ConditionApplied => $"{subject} gains a condition",
            CombatTriggerKind.Dropped => $"{subject} drops",
            CombatTriggerKind.TurnStarted => $"{subject} turn starts",
            CombatTriggerKind.TurnEnded => $"{subject} turn ends",
            _ => trigger.Kind.ToString(),
        };
    }

    private static CombatResult ResolveReadiedPayload(
        CombatState state,
        Guid reactorId,
        ReadiedAction readied,
        PendingReaction frame,
        CombatContext context,
        RngState rng)
    {
        if (!state.Combatants.TryGetValue(reactorId, out var reactor))
        {
            return Fail(state, rng, "Reacting combatant was not found.");
        }

        var payload = readied.Payload;
        var defaultTarget = payload.TargetId ?? frame.TriggerSubjectId;
        switch (payload.Kind)
        {
            case CombatActionKind.Attack:
                return ResolveAttack(
                    state,
                    reactor,
                    new CombatAction(CombatActionKind.Attack, reactorId, TargetId: defaultTarget),
                    context,
                    rng,
                    consumeAction: false);
            case CombatActionKind.Grapple:
                return ResolveGrappleOrShove(
                    state,
                    reactor,
                    new CombatAction(CombatActionKind.Grapple, reactorId, TargetId: defaultTarget),
                    context,
                    rng,
                    prone: false,
                    consumeAction: false);
            case CombatActionKind.Shove:
                return ResolveGrappleOrShove(
                    state,
                    reactor,
                    new CombatAction(CombatActionKind.Shove, reactorId, TargetId: defaultTarget),
                    context,
                    rng,
                    prone: true,
                    consumeAction: false);
            case CombatActionKind.Help:
                return ResolveHelp(
                    state,
                    reactor,
                    new CombatAction(CombatActionKind.Help, reactorId, TargetId: defaultTarget),
                    rng,
                    consumeAction: false);
            case CombatActionKind.Search:
                return ResolveSearch(
                    state,
                    reactor,
                    new CombatAction(CombatActionKind.Search, reactorId, SkillId: payload.SkillId),
                    context,
                    rng,
                    consumeAction: false);
            case CombatActionKind.Study:
                return ResolveStudy(
                    state,
                    reactor,
                    new CombatAction(CombatActionKind.Study, reactorId, TargetId: defaultTarget, SkillId: payload.SkillId),
                    context,
                    rng,
                    consumeAction: false);
            case CombatActionKind.Utilize:
                return ResolveUtilize(
                    state,
                    reactor,
                    new CombatAction(CombatActionKind.Utilize, reactorId, ObjectId: payload.ObjectId),
                    context,
                    rng,
                    consumeAction: false);
            case CombatActionKind.Move:
                return ResolveReadiedMove(state, reactorId, payload, context, rng);
            case CombatActionKind.CastSpell:
                return ResolveReadiedSpellRelease(state, reactorId, readied, payload, frame, context, rng);
            default:
                return Fail(state, rng, $"Unsupported readied payload '{payload.Kind}'.");
        }
    }

    private static CombatResult ResolveReadiedMove(
        CombatState state,
        Guid actorId,
        ReadiedPayload payload,
        CombatContext context,
        RngState rng)
    {
        if (!state.Combatants.TryGetValue(actorId, out var actor))
        {
            return Fail(state, rng, "Readied mover was not found.");
        }

        if (payload.Destination is not { } destination)
        {
            return Fail(state, rng, "Readied movement requires a destination.");
        }

        var pathError = ValidateReadiedMovePath(state, actor, destination, context, out var path, out var totalCost);
        if (pathError is not null)
        {
            return Fail(state, rng, pathError);
        }

        if (!state.Allowances.TryGetValue(actorId, out var allowances) || allowances.Reactions < 1)
        {
            return Fail(state, rng, "No Reaction remaining.");
        }

        state = WithAllowances(state, actorId, allowances with { Reactions = allowances.Reactions - 1 });
        var step = new SuspendedCombatStep(
            SuspendedStepKind.ReadiedMove,
            actorId,
            Destination: destination,
            Path: path,
            StepIndex: 0,
            BudgetFeet: EffectiveSpeed(actor, context.Content),
            OaChecked: false);
        var continuation = new PendingReaction(
            Guid.NewGuid(),
            PendingReactionKind.ReadiedAction,
            "Readied movement",
            actorId,
            ReactorId: null,
            Array.Empty<Guid>(),
            step);
        state = state with
        {
            Phase = CombatPhase.AwaitingReaction,
            PendingReactions = state.PendingReactions.Append(continuation).ToArray(),
        };
        _ = totalCost;
        return new CombatResult(state, rng, true, null, Array.Empty<CombatEvent>());
    }

    private static CombatResult ResolveReadiedSpellRelease(
        CombatState state,
        Guid reactorId,
        ReadiedAction readied,
        ReadiedPayload payload,
        PendingReaction frame,
        CombatContext context,
        RngState rng)
    {
        if (!state.Combatants.TryGetValue(reactorId, out var reactor) || reactor.Character is null || string.IsNullOrWhiteSpace(payload.SpellId))
        {
            return Fail(state, rng, "Readied spell caster or spell is missing.");
        }

        var content = context.Content;
        if (!content.Spells.TryGetValue(payload.SpellId, out var spell))
        {
            return Fail(state, rng, $"Unknown spell '{payload.SpellId}'.");
        }

        if (!state.Allowances.TryGetValue(reactorId, out var allowances) || allowances.Reactions < 1)
        {
            return Fail(state, rng, "No Reaction remaining.");
        }

        var plan = BuildSpellTargetingPlan(
            state,
            reactor,
            spell,
            payload.TargetId ?? (payload.TargetIds is { Count: > 0 } ? null : frame.TriggerSubjectId),
            payload.TargetIds,
            payload.Origin,
            context);
        if (plan.Error is not null)
        {
            return Fail(state, rng, plan.Error);
        }

        state = WithAllowances(state, reactorId, allowances with { Reactions = allowances.Reactions - 1 });
        var effectiveSlotLevel = readied.EffectiveSlotLevel ?? spell.Level;
        var scaledEffects = SpellRules.GetScaledEffects(spell, effectiveSlotLevel, reactor.Character.Level);
        var events = new List<CombatEvent>
        {
            new("spell_cast", reactorId, plan.TargetIds.Count == 1 ? plan.TargetIds[0] : null, effectiveSlotLevel, spell.Id),
        };

        if (!spell.Concentration && !spell.Duration.Concentration)
        {
            var (releasedCharacter, endedSpellId) = SpellRules.EndConcentration(reactor.Character);
            if (endedSpellId is not null)
            {
                events.Add(new CombatEvent("concentration_ended", reactorId, null, null, endedSpellId));
            }

            reactor = reactor with { Character = releasedCharacter };
            state = ReplaceCombatant(state, reactor);
        }

        var orderedTargets = OrderByInitiative(state, plan.TargetIds);
        state = ResolveSpellEffectCollection(
            state,
            reactor,
            spell,
            scaledEffects,
            orderedTargets,
            plan.Origin,
            payload.TargetId ?? frame.TriggerSubjectId,
            plan.IsAreaOrMulti,
            context,
            ref rng,
            events);
        state = CheckCombatEnd(state);
        return new CombatResult(state, rng, true, null, events);
    }

    private static CombatResult ResolveSearch(
        CombatState state,
        CombatantState actor,
        CombatAction action,
        CombatContext context,
        RngState rng,
        bool consumeAction = true)
    {
        if (!state.Allowances.TryGetValue(actor.Id, out var allowances) ||
            (consumeAction ? allowances.Actions < 1 : allowances.Reactions < 1))
        {
            return Fail(state, rng, consumeAction ? "No Action remaining." : "No Reaction remaining.");
        }

        if (actor.Character is null)
        {
            return Fail(state, rng, "Only characters can search.");
        }

        var skillId = string.IsNullOrWhiteSpace(action.SkillId) ? SkillIds.Perception : action.SkillId.Trim().ToLowerInvariant();
        if (!IsAllowedSearchSkill(skillId, context.Content))
        {
            return Fail(state, rng, "Search requires Insight, Medicine, Perception, or Survival.");
        }

        if (context.Scene is null)
        {
            return Fail(state, rng, "No active scene to search.");
        }

        allowances = consumeAction
            ? allowances with { Actions = allowances.Actions - 1 }
            : allowances with { Reactions = allowances.Reactions - 1 };
        state = WithAllowances(state, actor.Id, allowances);
        var derived = SkillRules.DeriveProficiencies(actor.Character.ProficiencyGrants);
        var checkContext = new CheckContext(actor.AbilityScores, actor.Character.Level, derived);
        var events = new List<CombatEvent>();
        var foundAny = false;
        foreach (var trapId in context.Scene.TrapIds)
        {
            if (!context.Content.Traps.TryGetValue(trapId, out var trap) || !trap.Hidden)
            {
                continue;
            }

            if (context.Exploration?.Traps.TryGetValue(trapId, out var trapState) == true && trapState.Detected)
            {
                continue;
            }

            var check = SkillRules.RollSkillCheck(checkContext, skillId, trap.DetectionDC, null, rng);
            rng = check.NextRngState;
            events.Add(new CombatEvent("skill_check", actor.Id, null, check.Total, $"{skillId}:{trap.DetectionDC}:{(check.Success ? "success" : "failure")}"));
            if (check.Success)
            {
                foundAny = true;
                events.Add(new CombatEvent("trap_detected", actor.Id, null, check.Total, trapId));
            }
        }

        foreach (var door in context.Scene.Doors.Where(door => door.Secret && door.DetectionDC is not null))
        {
            if (context.Exploration?.Doors.TryGetValue(door.Id, out var doorState) == true && doorState.Discovered)
            {
                continue;
            }

            var check = SkillRules.RollSkillCheck(checkContext, skillId, door.DetectionDC!.Value, null, rng);
            rng = check.NextRngState;
            events.Add(new CombatEvent("skill_check", actor.Id, null, check.Total, $"{skillId}:{door.DetectionDC}:{(check.Success ? "success" : "failure")}"));
            if (check.Success)
            {
                foundAny = true;
                events.Add(new CombatEvent("secret_door_discovered", actor.Id, null, check.Total, door.Id));
            }
        }

        if (events.Count == 0)
        {
            events.Add(new CombatEvent("search_complete", actor.Id, null, null, "nothing_new"));
        }
        else if (!foundAny)
        {
            events.Add(new CombatEvent("search_complete", actor.Id, null, null, "nothing_found"));
        }

        return new CombatResult(state, rng, true, null, events);
    }

    private static bool IsAllowedSearchSkill(string skillId, GameContent content)
        => skillId is SkillIds.Insight or SkillIds.Medicine or SkillIds.Perception or SkillIds.Survival &&
           content.Skills.ContainsKey(skillId);

    private static CombatResult ResolveStudy(
        CombatState state,
        CombatantState actor,
        CombatAction action,
        CombatContext context,
        RngState rng,
        bool consumeAction = true)
    {
        if (!state.Allowances.TryGetValue(actor.Id, out var allowances) ||
            (consumeAction ? allowances.Actions < 1 : allowances.Reactions < 1))
        {
            return Fail(state, rng, consumeAction ? "No Action remaining." : "No Reaction remaining.");
        }

        if (actor.Character is null)
        {
            return Fail(state, rng, "Only characters can study.");
        }

        var skillId = string.IsNullOrWhiteSpace(action.SkillId) ? SkillIds.Investigation : action.SkillId.Trim().ToLowerInvariant();
        if (!IsAllowedStudySkill(skillId, context.Content))
        {
            return Fail(state, rng, "Study requires Arcana, History, Investigation, Nature, or Religion.");
        }

        if (action.TargetId is not { } targetId || !state.Combatants.TryGetValue(targetId, out var target))
        {
            return Fail(state, rng, "Study requires a valid target.");
        }

        allowances = consumeAction
            ? allowances with { Actions = allowances.Actions - 1 }
            : allowances with { Reactions = allowances.Reactions - 1 };
        state = WithAllowances(state, actor.Id, allowances);
        var derived = SkillRules.DeriveProficiencies(actor.Character.ProficiencyGrants);
        var checkContext = new CheckContext(actor.AbilityScores, actor.Character.Level, derived);
        var check = SkillRules.RollSkillCheck(checkContext, skillId, 15, null, rng);
        rng = check.NextRngState;
        var events = new List<CombatEvent>
        {
            new("skill_check", actor.Id, targetId, check.Total, $"{skillId}:15:{(check.Success ? "success" : "failure")}"),
        };
        if (check.Success)
        {
            var info = BuildStudyInfo(target, context.Content);
            events.Add(new CombatEvent("studied", actor.Id, targetId, check.Total, info));
        }
        else
        {
            events.Add(new CombatEvent("studied", actor.Id, targetId, check.Total, "failure"));
        }

        return new CombatResult(state, rng, true, null, events);
    }

    private static bool IsAllowedStudySkill(string skillId, GameContent content)
        => skillId is SkillIds.Arcana or SkillIds.History or SkillIds.Investigation or SkillIds.Nature or SkillIds.Religion &&
           content.Skills.ContainsKey(skillId);

    private static string BuildStudyInfo(CombatantState target, GameContent content)
    {
        var parts = new List<string>();
        if (target.Resistances.Count > 0)
        {
            parts.Add($"Resistances: {string.Join(", ", target.Resistances)}");
        }

        if (target.Immunities.Count > 0)
        {
            parts.Add($"Immunities: {string.Join(", ", target.Immunities)}");
        }

        if (target.ConditionImmunities.Count > 0)
        {
            parts.Add($"Condition immunities: {string.Join(", ", target.ConditionImmunities)}");
        }

        if (target.ActiveEffects.Count > 0)
        {
            parts.Add($"Active effects: {string.Join(", ", target.ActiveEffects.Select(effect => effect.ConditionId ?? effect.Id))}");
        }

        var concentration = target.Character?.Spellcasting.ActiveConcentrationSpellId;
        if (!string.IsNullOrWhiteSpace(concentration))
        {
            var spellName = content.Spells.TryGetValue(concentration, out var spell) ? spell.Name : concentration;
            parts.Add($"Concentrating: {spellName}");
        }

        if (!string.IsNullOrWhiteSpace(target.MonsterId) && content.Monsters.TryGetValue(target.MonsterId, out var monster))
        {
            var actions = monster.Actions.Select(action => action.Name).ToArray();
            if (actions.Length > 0)
            {
                parts.Add($"Actions: {string.Join(", ", actions)}");
            }
        }

        return parts.Count == 0 ? "No notable defenses or effects observed." : string.Join("; ", parts);
    }

    private static CombatResult ResolveUtilize(
        CombatState state,
        CombatantState actor,
        CombatAction action,
        CombatContext context,
        RngState rng,
        bool consumeAction = true)
    {
        if (!state.Allowances.TryGetValue(actor.Id, out var allowances) ||
            (consumeAction ? allowances.Actions < 1 : allowances.Reactions < 1))
        {
            return Fail(state, rng, consumeAction ? "No Action remaining." : "No Reaction remaining.");
        }

        if (actor.Character is null)
        {
            return Fail(state, rng, "Only characters can utilize objects.");
        }

        if (context.Scene is null || string.IsNullOrWhiteSpace(action.ObjectId))
        {
            return Fail(state, rng, "Utilize requires a nearby scene object.");
        }

        var objectId = action.ObjectId.Trim();
        var separator = objectId.IndexOf(':', StringComparison.Ordinal);
        if (separator <= 0)
        {
            return Fail(state, rng, "Utilize object id must be door:<id>, trap:<id>, or loot:<id>.");
        }

        var kind = objectId[..separator].ToLowerInvariant();
        var id = objectId[(separator + 1)..];
        var operation = string.IsNullOrWhiteSpace(action.ActionName) ? string.Empty : action.ActionName.Trim().ToLowerInvariant();
        if (kind == "door")
        {
            return ResolveUtilizeDoor(state, actor, id, operation, context, rng, consumeAction, allowances);
        }

        if (kind == "trap")
        {
            return ResolveUtilizeTrap(state, actor, id, context, rng, consumeAction, allowances);
        }

        if (kind == "loot")
        {
            return ResolveUtilizeLoot(state, actor, id, context, rng, consumeAction, allowances);
        }

        return Fail(state, rng, $"Unsupported Utilize object '{objectId}'.");
    }

    private static CombatResult ResolveUtilizeDoor(
        CombatState state,
        CombatantState actor,
        string doorId,
        string operation,
        CombatContext context,
        RngState rng,
        bool consumeAction,
        CombatantAllowances allowances)
    {
        var sceneDoor = context.Scene!.Doors.FirstOrDefault(door => string.Equals(door.Id, doorId, StringComparison.OrdinalIgnoreCase));
        if (sceneDoor is null)
        {
            return Fail(state, rng, "Door was not found.");
        }

        var doorState = context.Exploration?.Doors.TryGetValue(sceneDoor.Id, out var runtime) == true
            ? runtime
            : new DoorRuntimeState(sceneDoor.Id, Unlocked: !sceneDoor.Locked);
        if (sceneDoor.Secret && !doorState.Discovered)
        {
            return Fail(state, rng, "You have not discovered that door.");
        }

        if (!IsAdjacent(actor.Position, new GridPosition(sceneDoor.X, sceneDoor.Y, sceneDoor.Z)))
        {
            return Fail(state, rng, "Move next to the door first.");
        }

        if (string.IsNullOrWhiteSpace(operation))
        {
            operation = doorState.Open ? "close" : "open";
        }

        var events = new List<CombatEvent>();
        if (operation is "open" or "close")
        {
            if (operation == "open" && sceneDoor.Locked && !doorState.Unlocked)
            {
                return Fail(state, rng, "The door is locked.");
            }

            if (operation == "open" && doorState.Open)
            {
                return Fail(state, rng, "The door is already open.");
            }

            if (operation == "close" && !doorState.Open)
            {
                return Fail(state, rng, "The door is already closed.");
            }

            state = ConsumeUtilizeAllowance(state, actor.Id, allowances, consumeAction, simpleObjectInteraction: true, out var allowed);
            if (!allowed)
            {
                return Fail(state, rng, "No Action remaining.");
            }

            events.Add(new CombatEvent(operation == "open" ? "door_opened" : "door_closed", actor.Id, null, null, sceneDoor.Id));
            return new CombatResult(state, rng, true, null, events);
        }

        if (operation == "pick")
        {
            if (!sceneDoor.Locked || doorState.Unlocked)
            {
                return Fail(state, rng, "The door is already unlocked.");
            }

            state = ConsumeUtilizeAllowance(state, actor.Id, allowances, consumeAction, simpleObjectInteraction: false, out var allowed);
            if (!allowed)
            {
                return Fail(state, rng, "No Action remaining.");
            }

            var derived = SkillRules.DeriveProficiencies(actor.Character!.ProficiencyGrants);
            var checkContext = new CheckContext(actor.AbilityScores, actor.Character.Level, derived);
            var dc = sceneDoor.UnlockDC ?? 12;
            var check = SkillRules.RollSkillCheck(checkContext, SkillIds.SleightOfHand, dc, null, rng);
            rng = check.NextRngState;
            events.Add(new CombatEvent("skill_check", actor.Id, null, check.Total, $"{SkillIds.SleightOfHand}:{dc}:{(check.Success ? "success" : "failure")}"));
            if (check.Success)
            {
                events.Add(new CombatEvent("door_unlocked", actor.Id, null, check.Total, sceneDoor.Id));
            }
            else
            {
                events.Add(new CombatEvent("door_pick_failed", actor.Id, null, check.Total, sceneDoor.Id));
            }

            return new CombatResult(state, rng, true, null, events);
        }

        return Fail(state, rng, $"Unsupported door Utilize operation '{operation}'.");
    }

    private static CombatResult ResolveUtilizeTrap(
        CombatState state,
        CombatantState actor,
        string trapId,
        CombatContext context,
        RngState rng,
        bool consumeAction,
        CombatantAllowances allowances)
    {
        if (!context.Content.Traps.TryGetValue(trapId, out var trap))
        {
            return Fail(state, rng, "Trap was not found.");
        }

        var trapState = context.Exploration?.Traps.TryGetValue(trapId, out var runtime) == true
            ? runtime
            : new TrapRuntimeState(trapId);
        if (!trapState.Detected)
        {
            return Fail(state, rng, "Trap must be detected before it can be disarmed.");
        }

        if (trapState.Disarmed)
        {
            return Fail(state, rng, "Trap is already disarmed.");
        }

        var placement = context.Scene!.TrapPlacements?.FirstOrDefault(item => string.Equals(item.TrapId, trapId, StringComparison.OrdinalIgnoreCase));
        if (placement is not null && !IsAdjacent(actor.Position, new GridPosition(placement.X, placement.Y, placement.Z)))
        {
            return Fail(state, rng, "Move next to the trap first.");
        }

        state = ConsumeUtilizeAllowance(state, actor.Id, allowances, consumeAction, simpleObjectInteraction: false, out var allowed);
        if (!allowed)
        {
            return Fail(state, rng, "No Action remaining.");
        }

        var derived = SkillRules.DeriveProficiencies(actor.Character!.ProficiencyGrants);
        var checkContext = new CheckContext(actor.AbilityScores, actor.Character.Level, derived);
        var (ability, skillId, toolId) = ParseSkillExpression(trap.DisarmSkill, context.Content);
        CheckResult check;
        if (skillId is not null)
        {
            check = SkillRules.RollSkillCheck(checkContext, skillId, trap.DisarmDC, null, rng, ability);
        }
        else if (toolId is not null)
        {
            check = SkillRules.RollToolCheck(checkContext, ability ?? Ability.Dexterity, toolId, trap.DisarmDC, null, rng);
        }
        else
        {
            check = SkillRules.RollAbilityCheck(checkContext, ability ?? Ability.Dexterity, trap.DisarmDC, null, rng);
        }

        rng = check.NextRngState;
        var events = new List<CombatEvent>
        {
            new("skill_check", actor.Id, null, check.Total, $"{skillId ?? ability?.ToString() ?? "ability"}:{trap.DisarmDC}:{(check.Success ? "success" : "failure")}"),
        };
        if (check.Success)
        {
            events.Add(new CombatEvent("trap_disarmed", actor.Id, null, check.Total, trapId));
        }

        return new CombatResult(state, rng, true, null, events);
    }

    private static CombatResult ResolveUtilizeLoot(
        CombatState state,
        CombatantState actor,
        string lootId,
        CombatContext context,
        RngState rng,
        bool consumeAction,
        CombatantAllowances allowances)
    {
        if (!Guid.TryParse(lootId, out var parsedLootId))
        {
            return Fail(state, rng, "Loot id is invalid.");
        }

        var drop = context.GroundLoot?.FirstOrDefault(loot =>
            loot.LootId == parsedLootId &&
            string.Equals(loot.SceneId, context.Scene!.Id, StringComparison.OrdinalIgnoreCase));
        if (drop is null)
        {
            return Fail(state, rng, "That loot is not in this area or has already been claimed.");
        }

        if (!IsAdjacent(actor.Position, new GridPosition(drop.X, drop.Y, drop.Z)))
        {
            return Fail(state, rng, "Move next to the loot first.");
        }

        state = ConsumeUtilizeAllowance(state, actor.Id, allowances, consumeAction, simpleObjectInteraction: true, out var allowed);
        if (!allowed)
        {
            return Fail(state, rng, "No Action remaining.");
        }

        return new CombatResult(state, rng, true, null, new[] { new CombatEvent("loot_picked_up", actor.Id, null, null, drop.LootId.ToString()) });
    }

    private static CombatState ConsumeUtilizeAllowance(
        CombatState state,
        Guid actorId,
        CombatantAllowances allowances,
        bool consumeAction,
        bool simpleObjectInteraction,
        out bool allowed)
    {
        allowed = true;
        if (!consumeAction)
        {
            if (allowances.Reactions < 1)
            {
                allowed = false;
                return state;
            }

            return WithAllowances(state, actorId, allowances with { Reactions = allowances.Reactions - 1 });
        }

        if (simpleObjectInteraction && allowances.FreeObjectInteraction)
        {
            return WithAllowances(state, actorId, allowances with { FreeObjectInteraction = false });
        }

        if (allowances.Actions < 1)
        {
            allowed = false;
            return state;
        }

        return WithAllowances(state, actorId, allowances with { Actions = allowances.Actions - 1 });
    }

    private static (Ability? Ability, string? SkillId, string? ToolId) ParseSkillExpression(string expression, GameContent content)
    {
        if (string.IsNullOrWhiteSpace(expression))
        {
            return (null, null, null);
        }

        foreach (var skill in content.Skills.Values)
        {
            if (expression.Contains(skill.Name, StringComparison.OrdinalIgnoreCase) ||
                expression.Contains(skill.Id, StringComparison.OrdinalIgnoreCase))
            {
                Ability? ability = null;
                foreach (var candidate in Enum.GetValues<Ability>())
                {
                    if (expression.Contains(candidate.ToString(), StringComparison.OrdinalIgnoreCase))
                    {
                        ability = candidate;
                        break;
                    }
                }
                return (ability, skill.Id, null);
            }
        }

        if (expression.Contains("tool", StringComparison.OrdinalIgnoreCase) || expression.Contains("kit", StringComparison.OrdinalIgnoreCase))
        {
            return (Ability.Dexterity, null, expression.Trim());
        }

        foreach (var ability in Enum.GetValues<Ability>())
        {
            if (expression.Contains(ability.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                return (ability, null, null);
            }
        }

        return (null, null, null);
    }

    private static bool IsAdjacent(GridPosition a, GridPosition b)
        => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)) <= 1;

    private static List<Guid> FindOpportunityAttackReactors(
        CombatState state,
        Guid actorId,
        GridPosition from,
        GridPosition to,
        CombatContext context)
    {
        if (!state.Combatants.TryGetValue(actorId, out var actor) || actor.IsDisengaged)
        {
            return new List<Guid>();
        }

        var reactors = new List<Guid>();
        foreach (var candidate in state.Combatants.Values)
        {
            if (candidate.Id == actorId ||
                string.Equals(candidate.Team, actor.Team, StringComparison.OrdinalIgnoreCase) ||
                candidate.IsDead ||
                candidate.Hp <= 0 ||
                candidate.IsStable ||
                IsIncapacitated(candidate, context.Content))
            {
                continue;
            }

            if (!state.Allowances.TryGetValue(candidate.Id, out var allowances) || allowances.Reactions < 1)
            {
                continue;
            }

            if (!CanSeeCombatant(candidate, actor, context))
            {
                continue;
            }

            var reachFeet = GetMeleeReachFeet(candidate, context.Content);
            if (GridDistanceFeet(candidate.Position, from) <= reachFeet &&
                GridDistanceFeet(candidate.Position, to) > reachFeet)
            {
                reactors.Add(candidate.Id);
            }
        }

        return OrderByInitiative(state, reactors);
    }

    private static bool CanSeeCombatant(CombatantState observer, CombatantState target, CombatContext context)
    {
        if (HasConditionMechanic(observer, context.Content, mechanics => mechanics.CannotSee))
        {
            return false;
        }

        if (target.ActiveEffects.Any(effect => string.Equals(effect.ConditionId, "invisible", StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        if (context.Scene is { } scene)
        {
            var doors = context.Exploration?.Doors ?? new Dictionary<string, DoorRuntimeState>(StringComparer.OrdinalIgnoreCase);
            if (!ExplorationRules.HasLineOfSight(scene, doors, observer.Position, target.Position))
            {
                return false;
            }
        }

        return true;
    }

    private static int GetMeleeReachFeet(CombatantState combatant, GameContent content)
    {
        if (combatant.Character is not null)
        {
            var weapon = InventoryRules.GetEquippedWeapon(combatant.Character.Inventory, content.Items);
            if (weapon?.Definition.Mechanics?.Weapon is { } weaponMechanics &&
                !string.Equals(weaponMechanics.Category, "Ranged", StringComparison.OrdinalIgnoreCase) &&
                !weaponMechanics.Category.Contains("Ranged", StringComparison.OrdinalIgnoreCase))
            {
                return weaponMechanics.Properties?.Contains(WeaponProperty.Reach) == true ? 10 : 5;
            }

            return 5;
        }

        if (!string.IsNullOrWhiteSpace(combatant.MonsterId) && content.Monsters.TryGetValue(combatant.MonsterId, out var monster))
        {
            var reach = 0;
            foreach (var action in monster.Actions)
            {
                if (action.Mechanics is null)
                {
                    continue;
                }

                if (action.Mechanics.ReachFeet is { } explicitReach && explicitReach > reach)
                {
                    reach = explicitReach;
                }
                else if (action.Mechanics.AttackBonus is not null && action.Mechanics.RangeNormalFeet is null && reach < 5)
                {
                    reach = 5;
                }
            }

            return reach > 0 ? reach : 5;
        }

        return 5;
    }

    private static List<Guid> OrderByInitiative(CombatState state, IEnumerable<Guid> ids)
    {
        var idList = ids.Distinct().ToList();
        if (idList.Count <= 1 || state.InitiativeOrder.Count == 0)
        {
            return idList;
        }

        var startIndex = Math.Clamp(state.CurrentTurnIndex + 1, 0, state.InitiativeOrder.Count - 1);
        var ordered = new List<Guid>();
        for (var offset = 0; offset < state.InitiativeOrder.Count; offset++)
        {
            var id = state.InitiativeOrder[(startIndex + offset) % state.InitiativeOrder.Count];
            if (idList.Contains(id))
            {
                ordered.Add(id);
            }
        }

        foreach (var id in idList.Where(id => !ordered.Contains(id)).OrderBy(id => id))
        {
            ordered.Add(id);
        }

        return ordered;
    }

    private static CombatState CompleteMoveStep(
        CombatState state,
        Guid actorId,
        GridPosition destination,
        int costFeet,
        GameContent content,
        List<CombatEvent> events)
    {
        if (!state.Combatants.TryGetValue(actorId, out var actor))
        {
            return state;
        }

        if (actor.IsDead || actor.Hp <= 0 || IsIncapacitated(actor, content))
        {
            events.Add(new CombatEvent("move_cancelled", actorId));
            return state;
        }

        if (!state.Allowances.TryGetValue(actorId, out var allowances) || allowances.MovementFeet < costFeet)
        {
            events.Add(new CombatEvent("move_cancelled", actorId, null, null, "Insufficient movement remaining."));
            return state;
        }

        state = WithAllowances(state, actorId, allowances with { MovementFeet = allowances.MovementFeet - costFeet });
        state = ReplaceCombatant(state, actor with { Position = destination, IsDisengaged = false });
        events.Add(new CombatEvent("moved", actorId, null, costFeet, $"({destination.X},{destination.Y})"));
        return state;
    }

    private static string? ValidateMoveDestination(
        CombatState state,
        CombatantState actor,
        GridPosition destination,
        CombatContext context)
    {
        if (context.Scene is not null)
        {
            var terrain = ExplorationRules.GetCellTerrain(context.Scene, destination.X, destination.Y, destination.Z);
            if (ExplorationRules.IsBlockingTerrain(terrain))
            {
                return "Destination is blocked.";
            }
        }

        var occupied = state.Combatants.Values.Any(c =>
            c.Id != actor.Id && !c.IsDead && c.Position.X == destination.X && c.Position.Y == destination.Y);
        return occupied ? "Destination is occupied." : null;
    }

    private static int ComputeStepCost(GridPosition destination, SceneDefinition? scene)
    {
        if (scene is not null)
        {
            var terrain = ExplorationRules.GetCellTerrain(scene, destination.X, destination.Y, destination.Z);
            if (ExplorationRules.IsDifficultTerrain(terrain))
            {
                return 10;
            }
        }

        return 5;
    }

    private static string? ValidateReadiedMovePath(
        CombatState state,
        CombatantState actor,
        GridPosition destination,
        CombatContext context,
        out List<GridPosition> path)
    {
        return ValidateReadiedMovePath(state, actor, destination, context, out path, out _);
    }

    private static string? ValidateReadiedMovePath(
        CombatState state,
        CombatantState actor,
        GridPosition destination,
        CombatContext context,
        out List<GridPosition> path,
        out int totalCost)
    {
        path = new List<GridPosition>();
        totalCost = 0;
        if (IsSpeedZero(actor, context.Content))
        {
            return "Creature speed is 0.";
        }

        var current = actor.Position;
        var maxBudget = EffectiveSpeed(actor, context.Content);
        var guard = 0;
        while (current != destination && guard++ < 128)
        {
            var nextX = current.X + Math.Sign(destination.X - current.X);
            var nextY = current.Y + Math.Sign(destination.Y - current.Y);
            var next = new GridPosition(nextX, nextY, destination.Z);
            var error = ValidateMoveDestination(state, actor, next, context);
            if (error is not null)
            {
                return error;
            }

            var stepCost = ComputeStepCost(next, context.Scene);
            totalCost += stepCost;
            if (totalCost > maxBudget)
            {
                return "Readied movement exceeds Speed.";
            }

            path.Add(next);
            current = next;
        }

        return path.Count == 0 ? "Readied movement destination is the current position." : null;
    }

    private static CombatResult ResolveCastSpell(
        CombatState state,
        CombatantState actor,
        CombatAction action,
        CombatContext context,
        RngState rng)
    {
        if (actor.Character is null || string.IsNullOrWhiteSpace(action.SpellId))
        {
            return Fail(state, rng, "Caster combatant and spell id are required.");
        }

        var content = context.Content;
        if (!content.Spells.TryGetValue(action.SpellId, out var spell))
        {
            return Fail(state, rng, $"Unknown spell '{action.SpellId}'.");
        }

        var plan = BuildSpellTargetingPlan(state, actor, spell, action.TargetId, action.TargetIds, action.Origin, context);
        if (plan.Error is not null)
        {
            return Fail(state, rng, plan.Error);
        }

        var allowanceKind = spell.CastingTime.Type switch
        {
            ActionType.BonusAction => "bonus",
            ActionType.Reaction => "reaction",
            _ => "action",
        };
        if (!state.Allowances.TryGetValue(actor.Id, out var allowances))
        {
            return Fail(state, rng, "No action allowances available.");
        }

        if ((allowanceKind == "action" && allowances.Actions < 1) ||
            (allowanceKind == "bonus" && allowances.BonusActions < 1) ||
            (allowanceKind == "reaction" && allowances.Reactions < 1))
        {
            return Fail(state, rng, $"No {allowanceKind} allowance remaining.");
        }

        var freeHands = InventoryRules.GetFreeHands(actor.Character.Inventory, content.Items);
        var hasFocus = InventoryRules.HasSpellFocusOrComponentPouch(actor.Character.Inventory, content.Items);
        var environment = new SpellCastEnvironment(InCombat: true, FreeHands: freeHands, HasSpellFocus: hasFocus, BonusActionSpellCastThisTurn: actor.CastBonusActionSpellThisTurn);
        SpellCastSource? source = action.SpellSource;
        if (source is null)
        {
            var options = SpellRules.GetCastOptions(actor.Character, content, spell.Id, environment);
            if (!options.CanCast)
            {
                return Fail(state, rng, options.Errors.FirstOrDefault() ?? "Cannot cast spell.");
            }

            source = options.Options.FirstOrDefault(o => spell.Level == 0 || o.Source.Kind == SpellCastSourceKind.SpellSlot)?.Source ?? options.Options[0].Source;
        }

        SpellCastResult cast;
        try
        {
            cast = SpellRules.CastSpell(actor.Character, content, spell.Id, source, environment);
        }
        catch (InvalidOperationException ex)
        {
            return Fail(state, rng, ex.Message);
        }

        allowances = allowanceKind switch
        {
            "bonus" => allowances with { BonusActions = allowances.BonusActions - 1 },
            "reaction" => allowances with { Reactions = allowances.Reactions - 1 },
            _ => allowances with { Actions = allowances.Actions - 1 },
        };
        state = WithAllowances(state, actor.Id, allowances);
        var updatedActor = actor with
        {
            Character = cast.Character,
            CastBonusActionSpellThisTurn = actor.CastBonusActionSpellThisTurn || allowanceKind == "bonus",
        };
        state = ReplaceCombatant(state, updatedActor);
        var eventTarget = action.TargetId ?? (plan.TargetIds.Count == 1 ? plan.TargetIds[0] : null);
        var events = new List<CombatEvent> { new("spell_cast", actor.Id, eventTarget, cast.EffectiveSlotLevel, spell.Id) };
        if (cast.StartedConcentration)
        {
            events.Add(new CombatEvent("concentration_started", actor.Id, null, null, spell.Id));
        }

        if (cast.EndedConcentrationSpellId is not null)
        {
            events.Add(new CombatEvent("concentration_ended", actor.Id, null, null, cast.EndedConcentrationSpellId));
        }

        var orderedTargets = OrderByInitiative(state, plan.TargetIds);
        state = ResolveSpellEffectCollection(
            state,
            updatedActor,
            spell,
            cast.Effects,
            orderedTargets,
            plan.Origin,
            action.TargetId,
            plan.IsAreaOrMulti,
            context,
            ref rng,
            events);
        state = CheckCombatEnd(state);
        return new CombatResult(state, rng, true, null, events);
    }

    private static SpellTargetingPlan BuildSpellTargetingPlan(
        CombatState state,
        CombatantState actor,
        SpellDefinition spell,
        Guid? targetId,
        IReadOnlyList<Guid>? targetIds,
        GridPosition? requestedOrigin,
        CombatContext context,
        bool allowDefaultTriggerTarget = false)
    {
        var targeting = spell.Mechanics?.Targeting;
        var kind = targeting?.Kind ?? SpellTargetKind.SingleCreature;
        var targets = new List<Guid>();
        var origin = requestedOrigin;
        var isAreaOrMulti = kind is SpellTargetKind.Area or SpellTargetKind.MultipleCreatures;
        if (kind == SpellTargetKind.Area)
        {
            var shape = targeting?.Shape ?? "Sphere";
            if (spell.Range.Type == RangeType.Self || string.Equals(shape, "Emanation", StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(shape, "Cone", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(shape, "Line", StringComparison.OrdinalIgnoreCase))
                {
                    if (spell.Range.Type != RangeType.Self)
                    {
                        if (origin is null)
                        {
                            return new SpellTargetingPlan(targets, origin, isAreaOrMulti, "Area spell requires an origin cell.");
                        }
                    }
                    else
                    {
                        if (origin is null)
                        {
                            return new SpellTargetingPlan(targets, origin, isAreaOrMulti, $"{spell.Name} requires a direction cell.");
                        }

                        if (origin.Value.X == actor.Position.X && origin.Value.Y == actor.Position.Y)
                        {
                            return new SpellTargetingPlan(targets, origin, isAreaOrMulti, "Direction cell must differ from caster position.");
                        }
                    }
                }
                else
                {
                    origin = actor.Position;
                }
            }
            else
            {
                if (origin is null)
                {
                    return new SpellTargetingPlan(targets, origin, isAreaOrMulti, "Area spell requires an origin cell.");
                }

                var rangeError = ValidateSpellRangeToCell(spell, actor, origin.Value);
                if (rangeError is not null)
                {
                    return new SpellTargetingPlan(targets, origin, isAreaOrMulti, rangeError);
                }
            }

            foreach (var combatant in state.Combatants.Values)
            {
                if (combatant.IsDead)
                {
                    continue;
                }

                if (spell.Range.Type == RangeType.Self &&
                    (string.Equals(shape, "Cone", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(shape, "Line", StringComparison.OrdinalIgnoreCase)) &&
                    combatant.Id == actor.Id)
                {
                    continue;
                }

                if (!IsInArea(shape, targeting?.SizeFeet ?? 5, origin!.Value, actor, combatant.Position, spell))
                {
                    continue;
                }

                if (!MatchesTargetFilter(targeting?.TargetFilter, actor, combatant))
                {
                    continue;
                }

                targets.Add(combatant.Id);
            }
        }
        else if (kind == SpellTargetKind.MultipleCreatures)
        {
            if (targetIds is { Count: > 0 })
            {
                targets.AddRange(targetIds);
            }
            else if (targetId is { } single)
            {
                targets.Add(single);
            }
            else if (spell.Range.Type == RangeType.Self)
            {
                targets.Add(actor.Id);
            }
            else
            {
                return new SpellTargetingPlan(targets, origin, isAreaOrMulti, "Spell requires one or more targets.");
            }

            targets = targets.Distinct().ToList();
            if (targeting?.MaxTargets is { } cap && targets.Count > cap)
            {
                return new SpellTargetingPlan(targets, origin, isAreaOrMulti, $"{spell.Name} can target at most {cap} creatures.");
            }

            foreach (var id in targets)
            {
                if (!state.Combatants.TryGetValue(id, out var target))
                {
                    return new SpellTargetingPlan(targets, origin, isAreaOrMulti, "Spell target is invalid.");
                }

                var rangeError = ValidateSpellRange(spell, actor, target);
                if (rangeError is not null)
                {
                    return new SpellTargetingPlan(targets, origin, isAreaOrMulti, rangeError);
                }

                if (!MatchesTargetFilter(targeting?.TargetFilter, actor, target))
                {
                    return new SpellTargetingPlan(targets, origin, isAreaOrMulti, $"Spell cannot target {target.Name}.");
                }
            }
        }
        else
        {
            Guid? resolvedTarget = targetId;
            if (resolvedTarget is null && kind is SpellTargetKind.Self or SpellTargetKind.Touch)
            {
                resolvedTarget = actor.Id;
            }

            var needsTarget = spell.Mechanics?.Effects.Any(e => e.Kind is "damage" or "healing" or "condition") == true;
            if (needsTarget && resolvedTarget is null && !allowDefaultTriggerTarget)
            {
                return new SpellTargetingPlan(targets, origin, isAreaOrMulti, "Spell requires a target.");
            }

            if (resolvedTarget is not null)
            {
                if (!state.Combatants.TryGetValue(resolvedTarget.Value, out var spellTarget))
                {
                    return new SpellTargetingPlan(targets, origin, isAreaOrMulti, "Spell target is invalid.");
                }

                var rangeError = ValidateSpellRange(spell, actor, spellTarget);
                if (rangeError is not null)
                {
                    return new SpellTargetingPlan(targets, origin, isAreaOrMulti, rangeError);
                }

                targets.Add(resolvedTarget.Value);
            }
            else if (kind is SpellTargetKind.Self or SpellTargetKind.Touch)
            {
                targets.Add(actor.Id);
            }
        }

        return new SpellTargetingPlan(targets, origin, isAreaOrMulti, null);
    }

    private static string? ValidateSpellRangeToCell(SpellDefinition spell, CombatantState actor, GridPosition cell)
    {
        var distanceFeet = GridDistanceFeet(actor.Position, cell);
        switch (spell.Range.Type)
        {
            case RangeType.Self:
                return cell == actor.Position ? null : "Spell origin must be your position.";
            case RangeType.Touch:
                return distanceFeet > 5 ? $"Spell origin is out of range ({distanceFeet} ft > 5 ft)." : null;
            case RangeType.Feet:
                return spell.Range.Value > 0 && distanceFeet > spell.Range.Value
                    ? $"Spell origin is out of range ({distanceFeet} ft > {spell.Range.Value} ft)."
                    : null;
            case RangeType.Miles:
                var maxFeet = spell.Range.Value * 5280;
                return spell.Range.Value > 0 && distanceFeet > maxFeet
                    ? $"Spell origin is out of range ({distanceFeet} ft > {spell.Range.Value} mi)."
                    : null;
            default:
                return null;
        }
    }

    private static bool IsInArea(
        string shape,
        int sizeFeet,
        GridPosition origin,
        CombatantState caster,
        GridPosition target,
        SpellDefinition spell)
    {
        var sizeSquares = Math.Max(1, (int)Math.Ceiling(sizeFeet / 5.0));
        if (string.Equals(shape, "Sphere", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(shape, "Cylinder", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(shape, "Emanation", StringComparison.OrdinalIgnoreCase))
        {
            return ChebyshevDistance(origin, target) <= sizeSquares;
        }

        if (string.Equals(shape, "Cube", StringComparison.OrdinalIgnoreCase))
        {
            return ChebyshevDistance(origin, target) <= sizeSquares / 2.0;
        }

        if (string.Equals(shape, "Cone", StringComparison.OrdinalIgnoreCase))
        {
            if (spell.Range.Type != RangeType.Self)
            {
                return false;
            }

            var apex = caster.Position;
            var dx = Math.Sign(origin.X - apex.X);
            var dy = Math.Sign(origin.Y - apex.Y);
            if (dx == 0 && dy == 0)
            {
                return false;
            }

            var vx = target.X - apex.X;
            var vy = target.Y - apex.Y;
            if (vx == 0 && vy == 0 || ChebyshevDistance(apex, target) > sizeSquares)
            {
                return false;
            }

            var length = Math.Sqrt((vx * vx) + (vy * vy));
            var directionLength = Math.Sqrt((dx * dx) + (dy * dy));
            var cosine = ((vx * dx) + (vy * dy)) / (length * directionLength);
            return cosine >= Math.Cos(Math.PI / 4) - 1e-9;
        }

        if (string.Equals(shape, "Line", StringComparison.OrdinalIgnoreCase))
        {
            if (spell.Range.Type != RangeType.Self)
            {
                return false;
            }

            var apex = caster.Position;
            var dx = Math.Sign(origin.X - apex.X);
            var dy = Math.Sign(origin.Y - apex.Y);
            if (dx == 0 && dy == 0)
            {
                return false;
            }

            var vx = target.X - apex.X;
            var vy = target.Y - apex.Y;
            if (vx == 0 && vy == 0 || ChebyshevDistance(apex, target) > sizeSquares)
            {
                return false;
            }

            return (vx * dy) - (vy * dx) == 0;
        }

        return false;
    }

    private static bool MatchesTargetFilter(string? filter, CombatantState caster, CombatantState target)
    {
        if (string.IsNullOrWhiteSpace(filter))
        {
            return true;
        }

        var normalized = filter.Trim().ToLowerInvariant();
        if (normalized is "self")
        {
            return target.Id == caster.Id;
        }

        if (normalized is "ally" or "allies" or "willing")
        {
            return string.Equals(target.Team, caster.Team, StringComparison.OrdinalIgnoreCase);
        }

        if (normalized is "enemy" or "enemies" or "hostile")
        {
            return !string.Equals(target.Team, caster.Team, StringComparison.OrdinalIgnoreCase);
        }

        if (normalized is "object" or "objects")
        {
            return false;
        }

        return true;
    }

    private static CombatState ResolveSpellEffectCollection(
        CombatState state,
        CombatantState actor,
        SpellDefinition spell,
        IReadOnlyList<ScaledSpellEffect> effects,
        IReadOnlyList<Guid> targetIds,
        GridPosition? origin,
        Guid? fallbackTargetId,
        bool isAreaOrMulti,
        CombatContext context,
        ref RngState rng,
        List<CombatEvent> events)
    {
        var content = context.Content;
        var resolution = spell.Mechanics?.Resolution;
        var damageTakenByTarget = new Dictionary<Guid, int>();
        foreach (var effect in effects)
        {
            var kind = effect.Kind.ToLowerInvariant();
            if (kind == "utility" || kind == "buff" || kind == "debuff" || kind == "summon" || kind == "teleport")
            {
                if (targetIds.Count == 0)
                {
                    events.Add(new CombatEvent("spell_effect", actor.Id, fallbackTargetId, null, effect.Kind));
                }
                else
                {
                    foreach (var targetId in targetIds)
                    {
                        events.Add(new CombatEvent("spell_effect", actor.Id, targetId, null, effect.Kind));
                    }
                }

                continue;
            }

            if (kind != "damage" && kind != "healing" && kind != "condition")
            {
                events.Add(new CombatEvent("spell_effect", actor.Id, targetIds.Count == 1 ? targetIds[0] : fallbackTargetId, null, effect.Kind));
                continue;
            }

            if (targetIds.Count == 0)
            {
                if (!isAreaOrMulti)
                {
                    return state;
                }

                continue;
            }

            if (kind == "damage")
            {
                if (effect.Dice is not { } damageDice)
                {
                    continue;
                }

                var damageType = effect.DamageType ?? DamageType.Force;
                if (resolution?.Kind == SpellResolutionKind.AttackRoll)
                {
                    foreach (var targetId in targetIds)
                    {
                        if (!state.Combatants.TryGetValue(targetId, out var attackTarget))
                        {
                            continue;
                        }

                        var bonus = SpellRules.GetSpellAttackBonus(actor.Character!, content);
                        var advantage = GetAttackAdvantage(actor, attackTarget, content);
                        var (roll, afterRoll) = rng.RollD20(advantage, bonus);
                        rng = afterRoll;
                        var natural = roll.Rolls[0];
                        var hit = natural != 1 && (natural == 20 || roll.Total >= attackTarget.ArmorClass);
                        events.Add(new CombatEvent("spell_attack_roll", actor.Id, targetId, roll.Total, hit ? (natural == 20 ? "critical" : "hit") : "miss"));
                        if (!hit)
                        {
                            continue;
                        }

                        var expression = natural == 20 ? damageDice with { Count = damageDice.Count * 2 } : damageDice;
                        var damage = RollDice(ref rng, expression);
                        state = ApplyDamageToState(state, targetId, damage, damageType, content, out var taken);
                        events.Add(new CombatEvent("damage", actor.Id, targetId, taken, damageType.ToString()));
                        damageTakenByTarget[targetId] = damageTakenByTarget.GetValueOrDefault(targetId) + taken;
                    }

                    continue;
                }

                var rolledDamage = RollDice(ref rng, damageDice);
                foreach (var targetId in targetIds)
                {
                    if (!state.Combatants.TryGetValue(targetId, out var damageTarget))
                    {
                        continue;
                    }

                    if (resolution?.Kind == SpellResolutionKind.SavingThrow && resolution.SaveAbility is { } saveAbility)
                    {
                        var dc = SpellRules.GetSpellSaveDC(actor.Character!, content);
                        var save = RollSavingThrow(damageTarget, saveAbility, dc, content, rng);
                        rng = save.Rng;
                        events.Add(new CombatEvent("saving_throw", targetId, null, save.Total, save.Success ? "success" : "failure"));
                        if (save.Success && !resolution.HalfOnSuccess)
                        {
                            continue;
                        }

                        var amount = save.Success ? rolledDamage / 2 : rolledDamage;
                        state = ApplyDamageToState(state, targetId, amount, damageType, content, out var taken);
                        events.Add(new CombatEvent("damage", actor.Id, targetId, taken, damageType.ToString()));
                        damageTakenByTarget[targetId] = damageTakenByTarget.GetValueOrDefault(targetId) + taken;
                    }
                    else
                    {
                        state = ApplyDamageToState(state, targetId, rolledDamage, damageType, content, out var taken);
                        events.Add(new CombatEvent("damage", actor.Id, targetId, taken, damageType.ToString()));
                        damageTakenByTarget[targetId] = damageTakenByTarget.GetValueOrDefault(targetId) + taken;
                    }
                }
            }
            else if (kind == "healing")
            {
                var amount = effect.Dice is { } healDice ? RollDice(ref rng, healDice) : 0;
                foreach (var targetId in targetIds)
                {
                    if (!state.Combatants.TryGetValue(targetId, out var healTarget))
                    {
                        continue;
                    }

                    state = ReplaceCombatant(state, HealCombatant(healTarget, amount));
                    events.Add(new CombatEvent("healed", actor.Id, targetId, amount));
                }
            }
            else if (kind == "condition")
            {
                if (string.IsNullOrWhiteSpace(effect.ConditionId))
                {
                    events.Add(new CombatEvent("spell_effect", actor.Id, targetIds.Count == 1 ? targetIds[0] : fallbackTargetId, null, "condition"));
                    continue;
                }

                foreach (var targetId in targetIds)
                {
                    if (!state.Combatants.TryGetValue(targetId, out var conditionTarget))
                    {
                        continue;
                    }

                    if (resolution?.Kind == SpellResolutionKind.SavingThrow && resolution.SaveAbility is { } condSaveAbility)
                    {
                        var dc = SpellRules.GetSpellSaveDC(actor.Character!, content);
                        var save = RollSavingThrow(conditionTarget, condSaveAbility, dc, content, rng);
                        rng = save.Rng;
                        events.Add(new CombatEvent("saving_throw", targetId, null, save.Total, save.Success ? "success" : "failure"));
                        if (save.Success)
                        {
                            continue;
                        }
                    }

                    state = ReplaceCombatant(state, ApplyCondition(conditionTarget, effect.ConditionId, actor.Id, GetSpellDurationRounds(spell), content));
                    events.Add(new CombatEvent("condition_applied", actor.Id, targetId, null, effect.ConditionId));
                }
            }
        }

        foreach (var (targetId, damageTaken) in damageTakenByTarget.OrderBy(pair => pair.Key))
        {
            if (damageTaken > 0)
            {
                state = CheckConcentrationOnDamage(state, targetId, damageTaken, content, ref rng, events);
            }
        }

        return state;
    }

    private static CombatState ReplaceTopFrame(CombatState state, PendingReaction frame)
    {
        var frames = state.PendingReactions.ToArray();
        if (frames.Length == 0)
        {
            return state;
        }

        frames[^1] = frame;
        return state with { PendingReactions = frames };
    }
}
