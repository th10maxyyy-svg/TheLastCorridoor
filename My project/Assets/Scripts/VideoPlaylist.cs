using UnityEngine;
using UnityEngine.Video;
using UnityEngine.Events;

[RequireComponent(typeof(VideoPlayer))]
public class VideoPlaylist : MonoBehaviour
{
    public VideoClip[] videos; // Put all 3 videos here in the Inspector
    public UnityEvent onPlaylistFinished;

    [Header("Which part of every video is shown (seconds, same order as the videos)")]
    [Tooltip("Where the reel starts")]
    public float[] startAt;
    [Tooltip("How long it runs. 0 = to its end")]
    public float[] runFor;
    [Tooltip("The projector room: the light between two films, the clown next to the screen")]
    public TheatreFilm theatre;
    /// <summary>The player pressed the skip key.</summary>
    public bool Skipped { get; private set; }
    private bool changing;

    [Header("Safety")]
    [Tooltip("Agar video kisi wajah se khatam hone ka signal na de (codec error waghera) to itne extra seconds baad khud aagay barh jao")]
    public float safetyExtraSeconds = 10f;

    private VideoPlayer videoPlayer;
    private int currentVideoIndex = 0;
    private bool finished = false;
    private float safetyDeadline = -1f;
    private long lastFrame = -1;
    private float lastMove;
    private const float Stuck = 4f;      // a film that does not move for so long will never run on this PC

    void Awake()
    {
        // Respawn after death: never replay the projector video
        if (IntroState.skipIntro)
        {
            VideoPlayer vp = GetComponent<VideoPlayer>();
            if (vp != null) { vp.playOnAwake = false; vp.Stop(); vp.enabled = false; }
            enabled = false;      // BUG FIX: the whole screen (this object) was switched off - after a death the film room had no screen any more
        }
    }

    void Start()
    {
        if (IntroState.skipIntro) return;

        videoPlayer = GetComponent<VideoPlayer>();

        if (videos == null || videos.Length == 0)
        {
            // Nothing to play - never leave the intro waiting forever
            Finish(false);
            return;
        }

        // Subscribe to the event that triggers when a video finishes
        videoPlayer.loopPointReached += PlayNextVideo;
        videoPlayer.errorReceived += OnVideoError;

        float totalLength = 0f;
        for (int i = 0; i < videos.Length; i++)
        {
            if (videos[i] != null) totalLength += Length(i) + 2f;
        }
        safetyDeadline = Time.time + totalLength + safetyExtraSeconds;

        // Play the first video
        PlayClip(0);
    }

    void Update()
    {
        if (finished || safetyDeadline < 0f) return;

        if (FilmSkip.Ask())
        {
            Skipped = true;
            Finish(true);
        }
        else if (!changing && videoPlayer.isPlaying && videoPlayer.time > StartOf(currentVideoIndex) + Length(currentVideoIndex) - TheatreFilm.Melt) PlayNextVideo(videoPlayer);
        else if (!changing && !Moves())
        {
            Debug.LogWarning("VideoPlaylist: film " + currentVideoIndex + " does not run on this PC - going on with the next one.");
            PlayNextVideo(videoPlayer);
        }
        else if (Time.time > safetyDeadline)
        {
            Debug.LogWarning("VideoPlaylist: Video never reported that it finished - continuing the intro anyway.");
            Finish(true);
        }
    }

    private bool Moves()
    {
        long f = videoPlayer.frame;
        if (f != lastFrame) { lastFrame = f; lastMove = Time.time; }
        return Time.time - lastMove < Stuck;
    }

    private void OnVideoError(VideoPlayer vp, string message)
    {
        Debug.LogWarning("VideoPlaylist: Video error (" + message + ") - skipping to the next one.");
        PlayNextVideo(vp);
    }

    private void PlayClip(int index)
    {
        currentVideoIndex = index;
        if (videos[index] == null)
        {
            PlayNextVideo(videoPlayer); // skip empty slots
            return;
        }
        StartCoroutine(ChangeReel(index));
    }

    private float StartOf(int i) => startAt != null && i < startAt.Length ? startAt[i] : 0f;
    private float Length(int i)
    {
        float all = videos[i] != null ? (float)videos[i].length - StartOf(i) : 0f;
        return runFor != null && i < runFor.Length && runFor[i] > 0f ? Mathf.Min(all, runFor[i]) : all;
    }

    /// <summary>The picture melts into the light of the lamp, the next film comes out of it.</summary>
    private System.Collections.IEnumerator ChangeReel(int index)
    {
        changing = true;
        if (theatre != null)
        {
            theatre.Leader(1f);
            if (index > 0) yield return new WaitForSeconds(TheatreFilm.Melt + 0.05f);
            if (index == 1) theatre.SomebodyIsThere();      // now that it is dark ...
            else if (index > 1) theatre.NobodyIsThere();
        }
        videoPlayer.Stop();
        videoPlayer.clip = videos[index];
        videoPlayer.Prepare();
        float t = 0f;
        while (t < 0.5f || (!videoPlayer.isPrepared && t < 5f)) { t += Time.deltaTime; yield return null; }
        if (finished) yield break;
        if (StartOf(index) > 0f && videoPlayer.canSetTime) videoPlayer.time = StartOf(index);
        videoPlayer.Play();
        yield return new WaitForSeconds(0.25f);
        if (finished) yield break;
        if (theatre != null) theatre.Leader(0f);
        lastMove = Time.time;
        changing = false;
    }

    void PlayNextVideo(VideoPlayer vp)
    {
        if (finished || videos.Length == 0) return;

        int next = currentVideoIndex + 1;

        // If we reached the end of the playlist
        if (next >= videos.Length)
        {
            Finish(false);
            return; // Stop playing
        }

        // Play the new video
        PlayClip(next);
    }

    private void Finish(bool stopVideo)
    {
        if (finished) return;
        finished = true;

        if (stopVideo && videoPlayer != null) videoPlayer.Stop();

        if (onPlaylistFinished != null)
        {
            onPlaylistFinished.Invoke();
        }
    }

    void OnDestroy()
    {
        if (videoPlayer != null)
        {
            videoPlayer.loopPointReached -= PlayNextVideo;
            videoPlayer.errorReceived -= OnVideoError;
        }
    }
}
