using UnityEngine;
using F1Game.Race.Rules;

namespace LocalFormulaRacing
{
    /// <summary>
    /// RaceManager track-limits subsystem (partial). Detects repeated off-track
    /// excursions, logs each sector event, escalates the warning count and applies
    /// the deletion/penalty tariff, surfacing the "n/3" status to the HUD. Split out
    /// of the RaceManager monolith verbatim - same class, same members, identical
    /// thresholds and call order; callers resolve in-class.
    /// </summary>
    public partial class RaceManager
    {
        void HandleTrackLimits(RaceParticipant participant)
        {
            if (participant == null || participant.lapTracker == null || Track == null || participant.finished || participant.isPitting || participant.pitLimiterUntilExit || participant.pitPhase != PitPhase.None)
            {
                return;
            }

            TrackProgress progress = participant.lapTracker.CurrentProgress;
            float lateral = Mathf.Abs(progress.lateralDistance);
            // Track-limits penalties must key off the actual (possibly hairpin-
            // widened) drivable surface, not the flat field - otherwise a car using
            // the extra tarmac a widened hairpin exists to provide would rack up
            // false track-limits warnings and penalties for it.
            float localHalfWidth = LocalHalfWidthAt(progress.distance);
            bool outsideWhiteLine = PenaltyRules.IsOutsideTrackLimits(lateral, localHalfWidth);
            bool gainedTime = participant.vehicle != null &&
                PenaltyRules.IsGainingTime(lateral, localHalfWidth, Mathf.Abs(participant.vehicle.CurrentSpeedKph));
            // Stewarding depth: capture whether the lap was already invalidated
            // BEFORE this call, so a "lap deleted" moment only fires once per
            // lap (the very first excursion) instead of every single frame the
            // car stays outside the line for the rest of that lap.
            bool alreadyInvalidated = participant.lapTracker.CurrentLapInvalidated;
            if (outsideWhiteLine)
            {
                participant.lapTracker.InvalidateCurrentLap();
                if (!alreadyInvalidated && participant.lapTracker.CurrentLapInvalidated && participant.isPlayer &&
                    CurrentSession == RaceWeekendSession.Qualifying)
                {
                    QueueHudToast("LAP DELETED - Sector " + progress.sector, ToastColorAmber);
                    PostEngineerMessage("Lap deleted, track limits in sector " + progress.sector + ". Push again on the next one.", false);
                }
            }

            if (IsScoredRaceSession && PenaltyRules.TickExcursion(outsideWhiteLine, gainedTime,
                    Time.deltaTime, ref participant.offTrackTimer, ref participant.excursionWarned))
            {
                participant.trackLimitWarnings++;
                // Stewarding depth: log the individual event (lap/sector) rather
                // than only the running count - capped so a persistent offender
                // over a long race can't grow this unbounded.
                int displayLap = participant.lapTracker.CompletedLaps + 1;
                participant.trackLimitEventLog.Add("Lap " + displayLap + " - Sector " + progress.sector);
                const int maxTrackLimitEventLog = 8;
                if (participant.trackLimitEventLog.Count > maxTrackLimitEventLog)
                {
                    participant.trackLimitEventLog.RemoveAt(0);
                }

                if (PenaltyRules.ShouldPenaliseTrackLimits(participant.trackLimitWarnings))
                {
                    participant.trackLimitWarnings = 0;
                    AddPenalty(participant, PenaltyRules.TrackLimitsPenaltySeconds, PenaltyRules.TrackLimitsReason);
                    if (participant.isPlayer)
                    {
                        SessionMessage = "Track limits: +5s";
                        QueueHudToast("5S PENALTY - TRACK LIMITS", ToastColorAmber);
                    }
                }
                else if (participant.isPlayer)
                {
                    // RaceHud already watches player.trackLimitWarnings itself and
                    // raises its own "TRACK LIMITS WARNING n/3" toast (see
                    // RaceHud.UpdateTopAccentFlash) - only SessionMessage (the small
                    // top status line) is set here, not a second QueueHudToast, to
                    // avoid showing the same warning twice. RaceHud reads the sector
                    // detail straight off trackLimitEventLog above.
                    SessionMessage = "Track limits warning " + participant.trackLimitWarnings + "/3";
                }
            }
        }

    }
}
