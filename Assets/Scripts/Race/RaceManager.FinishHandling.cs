using System.Collections.Generic;
using F1Game.Core.Events;
using F1Game.Race.Rules;
using UnityEngine;

namespace LocalFormulaRacing
{
    /// <summary>
    /// RaceManager per-participant finish + penalty subsystem (partial). Handles a
    /// car crossing the line for the last time (HandleFinish - the two-compound
    /// rule check, State.OnParticipantFinished, the flag radio call and the
    /// finish camera flourish), the finish-position radio line, the two-compound
    /// dry-tyre rule (gated by the unit-tested PenaltyRules), and the AddPenalty utility
    /// (penalty seconds/reason, the PenaltyIssuedEvent and the player-only timeline
    /// entry). Split out of the RaceManager monolith verbatim - same class, same
    /// members, identical penalty values and call order; callers resolve in-class.
    /// </summary>
    public partial class RaceManager
    {
        public bool CompoundRuleApplies => IsScoredRaceSession && !IsSprintRace &&
            !RaceDeclaredWet && !RaceAbandonedBeforeDistance &&
            RaceLaps >= PenaltyRules.TwoCompoundMinimumRaceLaps;

        public bool OwesDryCompound(RaceParticipant participant)
        {
            if (!CompoundRuleApplies || participant == null || participant.retired) return false;
            participant.CountDryCompoundsUsed(out int dry, out bool usedWet);
            return !usedWet && dry < 2;
        }

        bool chequeredFlag;
        public bool LeaderHasFinished => chequeredFlag;
        readonly List<RaceParticipant> crossings = new List<RaceParticipant>();

        void ResolveFinishCrossings()
        {
            if (crossings.Count == 0) return;
            crossings.Sort((a, b) =>
            {
                int order = a.lapTracker.LastCrossingTime.CompareTo(b.lapTracker.LastCrossingTime);
                if (order != 0) return order;
                int laps = b.lapTracker.CompletedLaps.CompareTo(a.lapTracker.CompletedLaps);
                return laps != 0 ? laps : a.gridPosition.CompareTo(b.gridPosition);
            });
            foreach (var car in crossings)
            {
                if (car.retired || car.finished) continue;
                if (!chequeredFlag && !car.lapTracker.CompletedRace) continue;
                if (!chequeredFlag && !car.isPlayer && PlayerParticipant != null && !PlayerParticipant.finished && !crossings.Contains(PlayerParticipant))
                    PostEngineerMessage("Leader has taken the flag. Finish at the next crossing.", true);
                chequeredFlag = true;
                car.lapTracker.TakeChequeredFlag();
                car.overrideArmed = false;
                if (car.vehicle) car.vehicle.SetOverrideModeArmed(false);
                HandleFinish(car);
            }
            crossings.Clear();
        }

        void HandleFinish(RaceParticipant participant)
        {
            if (participant == null || participant.finished || participant.lapTracker == null || State == null)
            {
                return;
            }

            if (participant.lapTracker.CompletedRace)
            {
                ApplyTwoCompoundRule(participant);
                State.OnParticipantFinished(participant, Mathf.Max(0f, participant.lapTracker.LastCrossingTime - raceStartTime));

                if (participant.isPlayer && !participant.disqualified && !engineerPodiumMessageSent)
                {
                    engineerPodiumMessageSent = true;
                    PostEngineerMessage("Chequered flag. Waiting for final classification.", true);

                    // Part 15/19: Cinematic race presentation gets a small finish-line
                    // camera flourish (a FOV punch-in) instead of nothing happening
                    // when the chequered flag falls.
                    if (Settings != null && Settings.Current.racePresentation >= 2 && participant.vehicle != null)
                    {
                        PlayerVehicleInput playerInput = participant.vehicle.GetComponent<PlayerVehicleInput>();
                        if (playerInput != null && playerInput.cameraRig != null)
                        {
                            playerInput.cameraRig.AddImpulseShake(0.14f);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Enforces the REAL dry-race tyre regulation: at least two different dry
        /// specifications must be used, on pain of disqualification.
        ///
        /// This replaces a "mandatory pit stop" rule carrying a +30s time penalty,
        /// which does not exist in F1. That rule never inspected which compounds
        /// were fitted (soft->soft complied), applied in wet races where the real
        /// requirement is void, and by making non-compliance a survivable time loss
        /// turned a hard rule into a strategy option.
        /// </summary>
        void ApplyTwoCompoundRule(RaceParticipant participant)
        {
            if (!CompoundRuleApplies || participant == null || participant.twoCompoundRuleChecked)
            {
                return;
            }

            participant.twoCompoundRuleChecked = true;

            int distinctDry;
            bool usedWet;
            participant.CountDryCompoundsUsed(out distinctDry, out usedWet);

            if (!PenaltyRules.ShouldDisqualifyForTwoCompoundRule(
                    CurrentSession == RaceWeekendSession.Qualifying,
                    IsTimeTrial,
                    RaceDeclaredWet,
                    usedWet,
                    RaceLaps,
                    distinctDry,
                    participant.retired))
            {
                return;
            }

            participant.disqualified = true;
            participant.penaltyReason = PenaltyRules.AppendPenaltyReason(participant.penaltyReason, PenaltyRules.TwoCompoundReason);
            GameEvents.Publish(new PenaltyIssuedEvent(
                participant.driverId,
                PenaltyKind.Disqualification,
                0f,
                PenaltyRules.TwoCompoundReason));

            GameLog.Warn("[RaceControl] " + participant.driverName +
                " disqualified: only " + distinctDry + " dry compound(s) used.");

            if (participant.isPlayer)
            {
                SessionMessage = "DISQUALIFIED: you must use two different dry compounds";
                PostEngineerMessage("We've been disqualified - the rules require two different dry compounds and we only ran one.", true, RaceAudioCue.Penalty);
                LogRaceControlHistory("DSQ", PenaltyRules.TwoCompoundReason);
            }
        }

        void AddPenalty(RaceParticipant participant, float seconds, string reason)
        {
            participant.penaltiesSeconds += seconds;
            participant.penaltyReason = PenaltyRules.AppendPenaltyReason(participant.penaltyReason, reason);
            GameEvents.Publish(new PenaltyIssuedEvent(
                participant.driverId,
                PenaltyKind.TimePenalty,
                seconds,
                reason));

            // Player-only: an AI penalty lands every few laps across a 21-car
            // field, which would flood a shared timeline with noise the player
            // has no reason to care about. Their own penalties are always
            // worth a timeline entry.
            if (participant.isPlayer)
            {
                LogRaceControlHistory("PENALTY", "+" + seconds.ToString("0") + "s - " + reason);
            }
        }

    }
}
