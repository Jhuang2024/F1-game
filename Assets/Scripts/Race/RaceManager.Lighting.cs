using UnityEngine;

namespace LocalFormulaRacing
{
    /// <summary>
    /// RaceManager lighting subsystem (partial). Builds the per-track lighting
    /// setup - the sun/key light, ambient and fog mood by track and weather, and
    /// the night-track floodlights (with the vertex-lit fill optimisation). Split
    /// out of the RaceManager monolith verbatim - same class, same members,
    /// identical light colours, intensities and render modes; callers resolve
    /// in-class.
    /// </summary>
    public partial class RaceManager
    {
        ReflectionProbe runtimeReflectionProbe;
        F1Game.Rendering.RaceOptics optics;
        bool nightGrade, twilightGrade;

        void CreateLighting()
        {
            string trackId = EventData == null || string.IsNullOrEmpty(EventData.trackId) ? "" : EventData.trackId;
            string weatherProfile = EventData == null || string.IsNullOrEmpty(EventData.weatherProfile) ? "" : EventData.weatherProfile.ToLowerInvariant();
            bool night = weatherProfile.Contains("night") || trackId.Contains("singapore") || trackId.Contains("las_vegas");
            bool twilight = weatherProfile.Contains("twilight") || trackId.Contains("abu_dhabi");
            nightGrade = night;
            twilightGrade = twilight;
            optics = raceWorld.AddComponent<F1Game.Rendering.RaceOptics>();
            bool desert = trackId.Contains("bahrain") || trackId.Contains("abu_dhabi") || trackId.Contains("qatar");
            bool coastal = trackId.Contains("jeddah") || trackId.Contains("miami") || trackId.Contains("zandvoort") || trackId.Contains("monaco") || trackId.Contains("baku");
            bool mountain = trackId.Contains("austria") || trackId.Contains("spa") || trackId.Contains("austin") || trackId.Contains("mexico");
            bool park = trackId.Contains("silverstone") || trackId.Contains("melbourne") || trackId.Contains("monza") || trackId.Contains("interlagos") || trackId.Contains("suzuka") || trackId.Contains("zandvoort");
            // Time trials are forced dry (see SessionStart/TrackManager
            // forceDryWeather), so the lighting mood must not go gloomy either.
            bool rainThreat = !IsTimeTrial && (weatherProfile.Contains("wet") || weatherProfile.Contains("mixed"));

            int quality = Settings == null ? 2 : Mathf.Clamp(Settings.Current.graphicsQuality, 0, 3);
            // Premium visual pass: the post chain follows the same mood the
            // lighting uses, and quality 0 ("Low") turns it off entirely.
            // Both post backends are configured here: the URP Volume service (only
            // active under a scriptable pipeline) and the restored Built-in
            // CameraPostFx OnRenderImage chain (only attached when no SRP is active,
            // see CameraRig) - whichever matches the active pipeline takes effect.
            F1Game.Rendering.RaceVolumeService.GlobalEnabled = quality > 0;
            F1Game.Rendering.RaceVolumeService.ConfigureMood(night, rainThreat, twilight);
            CameraPostFx.GlobalEnabled = quality > 0;
            CameraPostFx.ConfigureMood(night, rainThreat, twilight);
            // URP migration: AA/shadow settings now come from the quality
            // level's pipeline tier asset; direct QualitySettings field writes
            // were inert under URP. The service switches the Unity quality
            // level (and thus the URP-Low/Medium/High asset) from the game's
            // 0-3 quality setting.
            F1Game.Rendering.GraphicsPresetService.Apply(quality);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            if (twilight)
            {
                RenderSettings.ambientSkyColor = new Color(0.3f, 0.2f, 0.34f);
                RenderSettings.ambientEquatorColor = new Color(0.42f, 0.24f, 0.2f);
                RenderSettings.ambientGroundColor = new Color(0.1f, 0.07f, 0.09f);
            }
            else
            {
                // Night readability: the old night ambient (avg ~0.05-0.14) plus a
                // 0.08 directional rendered car bodies at the same luminance as the
                // asphalt - silhouettes vanished. Lifted to a "floodlit circuit"
                // level that keeps the night mood but lets shapes read.
                RenderSettings.ambientSkyColor = night ? new Color(0.14f, 0.19f, 0.30f) : (rainThreat ? new Color(0.28f, 0.36f, 0.42f) : new Color(0.42f, 0.58f, 0.74f));
                RenderSettings.ambientEquatorColor = night ? new Color(0.09f, 0.13f, 0.20f) : (rainThreat ? new Color(0.28f, 0.32f, 0.34f) : new Color(0.45f, 0.42f, 0.38f));
                RenderSettings.ambientGroundColor = night ? new Color(0.025f, 0.028f, 0.045f) : (rainThreat ? new Color(0.08f, 0.09f, 0.1f) : (park ? new Color(0.12f, 0.18f, 0.12f) : new Color(0.18f, 0.16f, 0.14f)));
            }

            RenderSettings.reflectionIntensity = rainThreat ? .96f : .87f;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            // Premium visual pass: the old densities (0.00015-0.00024, exp-
            // squared) were effectively invisible inside the 2.6km draw
            // distance - the ground plane met the sky as a hard line with no
            // aerial perspective at all. These values leave the first ~300m
            // crisp and fade the far scenery gently into the horizon haze.
            // Scenery-visibility fix (per report - "so much stuff loaded but
            // none of that shows up on the race track but the asphalt"): with
            // exp-squared fog, 0.00065 leaves ~6% contrast at 2.6km - and the
            // scenery build-out pushed the mountain backdrop/city skylines out
            // to ~2-3km, so the entire backdrop fogged into the sky colour and
            // "nothing showed up". Densities cut so the backdrop reads as real
            // silhouettes (~35-60% contrast at 2.5km) while the near 400m stays
            // crisp; rain keeps the heaviest haze but still shows shapes.
            RenderSettings.fogDensity = rainThreat ? 0.0006f : (mountain ? 0.00042f : 0.00036f);
            Color dryFog = desert ? new Color(0.65f, 0.55f, 0.42f)
                : (coastal ? new Color(0.5f, 0.62f, 0.68f)
                : (mountain ? new Color(0.4f, 0.5f, 0.46f)
                : new Color(0.44f, 0.54f, 0.52f)));
            if (twilight)
            {
                dryFog = new Color(0.48f, 0.3f, 0.3f);
            }

            RenderSettings.fogColor = night ? new Color(0.015f, 0.02f, 0.035f) : (rainThreat ? new Color(0.28f, 0.34f, 0.36f) : dryFog);
            GameObject lightObject = new GameObject("Primary Sun");
            lightObject.transform.SetParent(raceWorld.transform);
            lightObject.transform.rotation = Quaternion.Euler(night ? 27f : (twilight ? 12f : (desert ? 32f : (mountain ? 38f : 48f))), desert ? -42f : (coastal ? -30f : -56f), 0f);
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            // Night: 0.28 reads as strong track floodlighting (the old 0.08 was
            // effectively unlit and left cars indistinguishable from the road).
            light.intensity = night ? 0.28f : (twilight ? 1.12f : (desert ? 1.78f : (coastal ? 1.63f : 1.53f)));
            light.color = night ? new Color(0.6f, 0.7f, 1f)
                : (twilight ? new Color(1f, 0.62f, 0.4f)
                : (rainThreat ? new Color(0.76f, 0.86f, 0.92f)
                : (desert ? new Color(1f, 0.85f, 0.65f)
                : (coastal ? new Color(1f, 0.94f, 0.85f)
                : new Color(0.98f, 0.96f, 0.94f)))));
            // Soft shadows: under URP the actual PCF cost is governed by the
            // active pipeline tier asset - URP-Low has soft shadows unsupported,
            // so low-end presets automatically degrade this to hard filtering
            // while Medium and up get properly filtered penumbrae. (The old
            // hard-coded Hard setting dated from the Built-in-RP revert, where
            // the per-frame soft filter over thousands of primitive casters was
            // a dominant cost; the tier assets now make that trade per preset.)
            light.shadows = LightShadows.Soft;
            light.shadowStrength = night ? .48f : .86f;
            light.shadowBias = 0.12f;
            light.shadowNormalBias = 0.26f;

            // Premium visual pass: a real sky. This used to be
            // RenderSettings.skybox = null - the camera cleared to a flat fog
            // color, so every horizon in the game was a solid-colored wall,
            // the single loudest "prototype" signal in any screenshot. The
            // built-in procedural skybox gives a physically-shaded sky
            // gradient, horizon haze, and an actual sun disc driven by the
            // primary sun light above (RenderSettings.sun), tuned per
            // environment mood. Assigned BEFORE the reflection probe below
            // renders, so car paint and glass pick up the sky too.
            RenderSettings.sun = light;
            light.useColorTemperature = true;
            light.colorTemperature = night ? 7900f : twilight ? 4500f : rainThreat ? 7150f : 5730f;
            Shader proceduralSky = Shader.Find("Skybox/Procedural");
            if (proceduralSky != null)
            {
                Material sky = new Material(proceduralSky);
                sky.name = "Race sky";
                sky.SetFloat("_SunSize", twilight ? 0.06f : 0.045f);
                sky.SetFloat("_SunSizeConvergence", 5f);
                sky.SetFloat("_AtmosphereThickness",
                    night ? 0.5f : (twilight ? 1.35f : (rainThreat ? 1.75f : (desert ? 0.9f : 1.05f))));
                sky.SetColor("_SkyTint",
                    night ? new Color(0.18f, 0.22f, 0.38f)
                    : (rainThreat ? new Color(0.38f, 0.42f, 0.46f)
                    : (desert ? new Color(0.55f, 0.5f, 0.42f)
                    : new Color(0.5f, 0.52f, 0.56f))));
                sky.SetColor("_GroundColor",
                    night ? new Color(0.03f, 0.035f, 0.05f)
                    : (rainThreat ? new Color(0.25f, 0.27f, 0.28f)
                    : (desert ? new Color(0.45f, 0.38f, 0.28f)
                    : (park ? new Color(0.26f, 0.32f, 0.24f) : new Color(0.32f, 0.31f, 0.29f)))));
                sky.SetFloat("_Exposure",
                    night ? 0.12f : (twilight ? 1.15f : (rainThreat ? 0.85f : 1.3f)));
                RenderSettings.skybox = sky;
            }

            GameObject fill = new GameObject("Atmospheric Fill");
            fill.transform.SetParent(raceWorld.transform);
            fill.transform.position = new Vector3(40f, 40f, -40f);
            Light fillLight = fill.AddComponent<Light>();
            fillLight.type = LightType.Point;
            fillLight.intensity = night ? 1.8f : 0.64f;
            fillLight.range = 350f;
            fillLight.shadows = LightShadows.None;
            // Performance: a 350m-range pixel point light in Built-in Forward adds an
            // extra per-object forward pass to everything it touches. As a broad
            // ambient fill it does not need per-pixel quality, so render it as a cheap
            // vertex light instead.
            fillLight.renderMode = LightRenderMode.ForceVertex;

            // Performance fix: this was Realtime + EveryFrame - a full 6-face
            // cubemap re-render of the ENTIRE scene, every single frame, on
            // top of the main camera's own render. With a procedurally built
            // track carrying thousands of objects, this alone was enough to
            // crater the frame rate (users reporting ~20fps). A single
            // ViaScripting refresh right after the track/lighting finishes
            // building captures the same reflection once and never re-renders
            // it - correct for a track that doesn't change shape mid-race.
            GameObject probeObject = new GameObject("Runtime reflection probe");
            probeObject.transform.SetParent(raceWorld.transform);
            probeObject.transform.position = new Vector3(40f, 18f, 40f);
            ReflectionProbe probe = probeObject.AddComponent<ReflectionProbe>();
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
            probe.intensity = RenderSettings.reflectionIntensity;
            probe.size = new Vector3(520f, 120f, 520f);
            // 512 faces: the probe renders once per session (ViaScripting, no
            // per-frame cost), so resolution only costs a few MB of cubemap
            // memory. 128 left visibly blocky sky/track reflections in car
            // paint and glass; 512 resolves the skyline cleanly.
            probe.resolution = quality >= 2 ? 512 : 256;
            probe.hdr = true;
            probe.farClipPlane = 4500f;
            probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            // Capture once in FitReflectionProbeToTrack, after track construction.
            // Held so FitReflectionProbeToTrack (SessionStart, after the track
            // builds) can refit this volume over the full circuit - see below.
            runtimeReflectionProbe = probe;

            clearSunIntensity = light.intensity;
            clearSunShadow = light.shadowStrength;
        }

        float clearSunIntensity, clearSunShadow;

        void ApplyWeatherLight(float coverage, bool immediate)
        {
            Light sun = RenderSettings.sun;
            if (!sun || nightGrade) return;
            float cloud = Mathf.InverseLerp(.29f, .92f, coverage);
            float blend = immediate ? 1f : 1f - Mathf.Exp(-Time.deltaTime * .15f);
            sun.intensity = Mathf.Lerp(sun.intensity, clearSunIntensity * (1f - cloud * .41f), blend);
            sun.shadowStrength = Mathf.Lerp(sun.shadowStrength, clearSunShadow * (1f - cloud * .72f), blend);
        }

        // Reflection coverage fix (the "only the start/finish straight is
        // reflective" problem): the probe above is created BEFORE the track
        // exists, with a fixed 520m box parked at the origin - which is exactly
        // the start/finish area. Every road renderer samples probes with Simple
        // usage, so only geometry overlapping that box ever received the probe's
        // reflection; the rest of the lap fell back to the dull default and read
        // matte no matter how glossy its material was (which is why the earlier
        // material-gloss passes changed nothing away from the start straight).
        // Called from SessionStart once the track is built: refits the volume
        // over the FULL circuit bounds and re-renders the cubemap - which now
        // also captures the actual built world instead of an empty sky.
        void FitReflectionProbeToTrack()
        {
            if (runtimeReflectionProbe == null || Track == null || Track.centerLine == null || Track.centerLine.Count == 0)
            {
                return;
            }

            Vector3 min = Track.centerLine[0];
            Vector3 max = Track.centerLine[0];
            for (int i = 1; i < Track.centerLine.Count; i++)
            {
                min = Vector3.Min(min, Track.centerLine[i]);
                max = Vector3.Max(max, Track.centerLine[i]);
            }

            Vector3 worldCenter = (min + max) * 0.5f;
            // Capture from above the circuit's centre: the road gloss only needs
            // a plausible sky/skyline environment, not a locally exact one, and
            // one shared capture is what the start straight already looked like.
            Transform probeTransform = runtimeReflectionProbe.transform;
            probeTransform.position = new Vector3(worldCenter.x, max.y + 20f, worldCenter.z);
            // Generous margin past the centreline bounds: kerbs, run-off and
            // barriers sit outside it, and a renderer only receives the probe if
            // its bounds overlap this box.
            runtimeReflectionProbe.size = new Vector3(
                max.x - min.x + 500f,
                max.y - min.y + 260f,
                max.z - min.z + 500f);
            runtimeReflectionProbe.center = worldCenter - probeTransform.position;
            if (QualitySettings.realtimeReflectionProbes) runtimeReflectionProbe.RenderProbe();
            Debug.Log("[ReflectionDiag] probe refit over full track: center=" + worldCenter +
                " size=" + runtimeReflectionProbe.size +
                " points=" + Track.centerLine.Count +
                " (was a fixed 520m box at the origin covering only start/finish)");
        }

    }
}
