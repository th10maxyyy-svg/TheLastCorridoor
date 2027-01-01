using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Watches the real frame rate (Auto quality only). If it stays well below the target for a few seconds of normal play,
/// the quality goes down one step. Loading moments and the first seconds of a scene are ignored.
/// </summary>
public class AdaptiveQualityWatcher : MonoBehaviour
{
    private const float Window = 4f;          // seconds per measurement
    private float ignoreUntil;
    private float sum; private int frames;
    private int slowWindows, easyWindows;
    private float nextCameraLook;
    private readonly FrameTiming[] timing = new FrameTiming[1];
    private double gpu; private int gpuFrames;

    void OnEnable() { SceneManager.sceneLoaded += OnLoaded; ignoreUntil = Time.unscaledTime + 8f; }
    void OnDisable() { SceneManager.sceneLoaded -= OnLoaded; }
    private void OnLoaded(Scene s, LoadSceneMode m)
    {
        // a change of the level while everything is loading anyway cannot be felt
        if (easyWindows >= 15) GraphicsQuality.StepUpAuto();
        GraphicsQuality.ApplyTextures();
        easyWindows = 0;
        ignoreUntil = Time.unscaledTime + 8f; sum = 0f; frames = 0; slowWindows = 0; nextCameraLook = 0f;
    }

    void Update()
    {
        GraphicsQuality.Tick();      // delayed heavy graphics changes from the Settings menu
        if (Time.unscaledTime >= nextCameraLook) { nextCameraLook = Time.unscaledTime + 0.5f; GraphicsQuality.SmoothEdges(); }   // also the cameras of cinematics
        if (GraphicsQuality.Chosen != GraphicsQuality.Level.Auto) { sum = 0f; frames = 0; return; }
        if (Time.unscaledTime < ignoreUntil || Time.timeScale <= 0.01f) { sum = 0f; frames = 0; return; }

        float dt = Time.unscaledDeltaTime;
        if (dt > 0.5f) return;                 // a single hitch (loading, alt-tab) is not "slow"
        sum += dt; frames++;
        FrameTimingManager.CaptureFrameTimings();
        if (FrameTimingManager.GetLatestTimings(1, timing) > 0 && timing[0].gpuFrameTime > 0.1) { gpu += timing[0].gpuFrameTime; gpuFrames++; }
        if (sum < Window) return;

        float fps = frames / sum;
        double gpuMs = gpuFrames > 0 ? gpu / gpuFrames : 1000.0;
        sum = 0f; frames = 0; gpu = 0; gpuFrames = 0;
        int target = GraphicsQuality.TargetFps, cap = Application.targetFrameRate;
        if (cap > 0 && (target <= 0 || cap < target)) target = cap;      // held back on purpose is not "slow"
        float limit = target > 0 ? Mathf.Min(40f, target * 0.75f) : 40f;
        if (fps < limit)
        {
            slowWindows++;
            if (slowWindows >= 2)                      // slow for ~8 s in a row
            {
                slowWindows = 0;
                if (GraphicsQuality.StepDownAuto()) ignoreUntil = Time.unscaledTime + 3f;
            }
        }
        else
        {
            slowWindows = 0;
            if (target > 0 && fps > target * 0.95f && gpuMs < 500.0 / target) easyWindows++;     // the card slept half of the time
            else easyWindows = Mathf.Max(0, easyWindows - 2);
        }
    }
}
