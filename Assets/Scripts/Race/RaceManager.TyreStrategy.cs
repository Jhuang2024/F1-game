using F1Game.Race.Rules;
using UnityEngine;

namespace LocalFormulaRacing
{
    /// <summary>
    /// RaceManager tyre-compound-selection subsystem (partial). Chooses the
    /// starting compound per participant (player selection or time-trial soft; AI
    /// weather-appropriate wets/inters or a random dry pick) and the next pit
    /// compound (weather override, then the short-stint faster-compound reach, then
    /// the Soft->Medium->Hard ladder). Split out of the RaceManager monolith
    /// verbatim - same class, same members, identical RNG call order and the
    /// aggression/stint-length heuristics; callers resolve in-class.
    /// </summary>
    public partial class RaceManager
    {
        TyreCompound StartingTyreForParticipant(bool player)
        {
            if (player)
            {
                // Time trial is a pure lap-time exercise: always start the player on
                // the fastest slick, whatever compound was last selected elsewhere.
                if (IsTimeTrial)
                {
                    return TyreCompound.Soft;
                }

                // Wet-race fairness fix (per report - "unexpected wet weather in
                // an expected dry race: all the AI are on inters but I'm on
                // slicks"): weather is rolled per race AFTER the player picks
                // their compound in the pre-race menu, and only the AI branch
                // below reacted to it - a surprise wet race put every AI on the
                // correct rain tyre while the player was left on their
                // pre-selected slick. The player's garage now fits the same
                // weather-correct compound the AI get at the grid; the player's
                // own selection still applies whenever the race starts dry.
                if (Track != null && (Track.weather == WeatherState.HeavyRain || Track.weather == WeatherState.LightRain))
                {
                    return Track.weather == WeatherState.HeavyRain ? TyreCompound.Wet : TyreCompound.Intermediate;
                }

                // Dry-race fairness fix, the mirror of the wet fix above (per
                // report - "when it's supposed to be wet and it's actually dry
                // I'm the only one stuck on inters"): the pre-race selection
                // (or one persisted from a wet weekend) can be a rain compound
                // while the race actually rolls dry - every AI does its dry
                // roll below while the player alone gridded on inters/wets. No
                // real garage sends a car to a dry grid on rain tyres; fit the
                // same temperature-aware dry pick the AI use. A dry-compound
                // selection (soft/medium/hard) is still honoured untouched.
                TyreCompound selected = Settings.SelectedTyreCompound;
                if (selected == TyreCompound.Intermediate || selected == TyreCompound.Wet)
                {
                    float dryTempC = Track != null ? Track.trackTemperatureC : TyreStrategyRules.StandardTrackTempC;
                    return (TyreCompound)TyreStrategyRules.DryStartCompoundFromRoll(1, dryTempC);
                }

                return selected;
            }

            if (Track != null && (Track.weather == WeatherState.HeavyRain || Track.weather == WeatherState.LightRain))
            {
                return Track.weather == WeatherState.HeavyRain ? TyreCompound.Wet : TyreCompound.Intermediate;
            }

            // RNG stays here (call order unchanged); the 0-2 roll -> compound
            // mapping is the engine-free TyreStrategyRules.DryStartCompoundFromRoll.
            // The temperature-aware overload keeps the AI from starting on a soft
            // that a hot track would burn through inside a single lap.
            int roll = Random.Range(0, 3);
            float startTrackTempC = Track != null ? Track.trackTemperatureC : TyreStrategyRules.StandardTrackTempC;
            return (TyreCompound)TyreStrategyRules.DryStartCompoundFromRoll(roll, startTrackTempC);
        }

        public bool WantsRainTyres(RaceParticipant participant)
        {
            var tyres = participant?.vehicle?.Tyres;
            bool rainTyre = tyres != null && (tyres.Compound == TyreCompound.Intermediate ||
                tyres.Compound == TyreCompound.Wet);
            return TyreStrategyRules.WantsRainTyres(trackWetness01, rainTyre);
        }

        TyreCompound NextPitCompound(RaceParticipant participant)
        {
            if (participant == null) return TyreCompound.Medium;
            if (WantsRainTyres(participant))
                return Track != null && Track.weather == WeatherState.HeavyRain && trackWetness01 >= .7f
                    ? TyreCompound.Wet : TyreCompound.Intermediate;

            if (participant.vehicle == null || participant.vehicle.Tyres == null)
            {
                return TyreCompound.Medium;
            }

            // Smarter AI strategy: fit the softest (fastest) compound whose stint
            // life at THIS track temperature still reaches the flag, so the stop is
            // the last one instead of committing to another. The dry decision lives
            // in the engine-free TyreStrategyRules (which owns the temperature->
            // stint-length gradient); this partial owns the live state reads (laps
            // remaining, the session track temperature) and the wet/inter override
            // above, and delegates the dry pick. A hotter track shortens every
            // stint there, so the same call naturally reaches for harder rubber and
            // more stops. The compound codes match the TyreCompound enum ordering,
            // so the cast is exact.
            int lapsRemainingAfterStop = participant.lapTracker == null ? RaceLaps : Mathf.Max(0, RaceLaps - participant.lapTracker.CompletedLaps);
            float trackTempC = Track != null ? Track.trackTemperatureC : TyreStrategyRules.StandardTrackTempC;
            TyreCompound pick = (TyreCompound)TyreStrategyRules.NextDryCompound(lapsRemainingAfterStop, trackTempC);

            // Two-compound rule compliance. NextDryCompound picks purely on stint
            // life and has no idea what this car has already run, so on a long-life
            // circuit it would hand a car the SAME compound it started on - which
            // satisfies no rule and, now that the real regulation is enforced, is a
            // disqualification. If this car still owes a second dry specification,
            // shift the pick to the nearest different one.
            if (CompoundRuleApplies)
            {
                int distinctDry;
                bool usedWet;
                participant.CountDryCompoundsUsed(out distinctDry, out usedWet);
                if (!usedWet && distinctDry < 2 && pick == participant.startingCompound)
                {
                    // One step harder is the safe default (longer stint, and it is
                    // what a real team does when covering off the rule late);
                    // fall back to one step softer if we started on the hardest.
                    pick = participant.startingCompound == TyreCompound.Hard
                        ? TyreCompound.Medium
                        : (participant.startingCompound == TyreCompound.Medium ? TyreCompound.Hard : TyreCompound.Medium);
                }
            }

            return pick;
        }

    }
}
