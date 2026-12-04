// UnityEngine.Video: VideoClip imported from a movie file (size, frame rate and length read with ffprobe) and a VideoPlayer that
// decodes it with ffmpeg into its target RenderTexture as play time advances (RenderMode.RenderTexture; no audio, no camera planes).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using MiniUnity;

namespace UnityEngine.Video
{
    public sealed partial class VideoClip
    {
        internal string m_SourceFile;
        internal uint m_Width, m_Height;
        internal double m_FrameRate, m_Length;
        internal ulong m_FrameCount;

        public string originalPath => m_SourceFile ?? "";
        public ulong frameCount => m_FrameCount;
        public double frameRate => m_FrameRate;
        public double length => m_Length;
        public uint width => m_Width;
        public uint height => m_Height;
        public uint pixelAspectRatioNumerator => 1;
        public uint pixelAspectRatioDenominator => 1;
        public bool sRGB => true;
        public ushort audioTrackCount => 0;

        /// <summary>A clip for a movie file: its first video stream's size, frame rate and duration (ffprobe), zero when unreadable.</summary>
        internal static VideoClip FromFile(string file)
        {
            var clip = new VideoClip { m_SourceFile = file };
            try
            {
                var psi = new ProcessStartInfo("ffprobe", $"-v error -select_streams v:0 -show_entries stream=width,height,avg_frame_rate,nb_frames:format=duration -of default=noprint_wrappers=1 \"{file}\"")
                { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
                using var p = Process.Start(psi);
                var text = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                foreach (var line in text.Split('\n'))
                {
                    var kv = line.Trim().Split('=', 2);
                    if (kv.Length != 2) continue;
                    var v = kv[1];
                    switch (kv[0])
                    {
                        case "width": uint.TryParse(v, out clip.m_Width); break;
                        case "height": uint.TryParse(v, out clip.m_Height); break;
                        case "nb_frames": ulong.TryParse(v, out clip.m_FrameCount); break;
                        case "duration": double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out clip.m_Length); break;
                        case "avg_frame_rate":
                            var f = v.Split('/');
                            if (f.Length == 2 && double.TryParse(f[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var n) && double.TryParse(f[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && d > 0) clip.m_FrameRate = n / d;
                            break;
                    }
                }
                if (clip.m_FrameCount == 0 && clip.m_FrameRate > 0) clip.m_FrameCount = (ulong)Math.Round(clip.m_Length * clip.m_FrameRate);
            }
            catch (Exception) { }
            return clip;
        }
    }

    public sealed partial class VideoPlayer
    {
        static readonly List<VideoPlayer> s_Active = new();
        static readonly HashSet<VideoPlayer> s_Open = new();
        static bool s_ExitHooked;

        VideoClip m_Clip;
        RenderTexture m_Target;
        VideoRenderMode m_RenderMode = VideoRenderMode.MaterialOverride;
        VideoAudioOutputMode m_AudioOutput = VideoAudioOutputMode.Direct;
        VideoSource m_Source = VideoSource.VideoClip;
        string m_Url = "";
        bool m_PlayOnAwake = true, m_Loop, m_WaitFirst = true, m_SkipOnDrop = true;
        bool m_Playing, m_Paused, m_Prepared;
        float m_Speed = 1;
        double m_Time;
        long m_Frame = -1;
        Process m_Decoder;
        Stream m_Out;
        byte[] m_Buf;
        int m_BufW, m_BufH;

        public event EventHandler prepareCompleted;
        public event EventHandler loopPointReached;
        public event EventHandler started;

        public VideoSource source { get => m_Source; set => m_Source = value; }
        public string url { get => m_Url; set { m_Url = value ?? ""; Close(); } }
        public VideoClip clip { get => m_Clip; set { if (m_Clip == value) return; m_Clip = value; Close(); } }
        public VideoRenderMode renderMode { get => m_RenderMode; set => m_RenderMode = value; }
        public RenderTexture targetTexture { get => m_Target; set => m_Target = value; }
        public Texture texture => m_Target;
        public bool isPrepared => m_Prepared;
        public bool waitForFirstFrame { get => m_WaitFirst; set => m_WaitFirst = value; }
        public bool playOnAwake { get => m_PlayOnAwake; set => m_PlayOnAwake = value; }
        public bool isPlaying => m_Playing && !m_Paused;
        public bool isPaused => m_Paused;
        public bool canSetTime => true;
        public double time { get => m_Time; set { m_Time = Math.Max(0, value); Close(); } }
        public long frame { get => Math.Max(0, m_Frame); set => time = frameRate > 0 ? value / (double)frameRate : 0; }
        public double clockTime => m_Time;
        public bool canStep => true;
        public bool canSetPlaybackSpeed => true;
        public float playbackSpeed { get => m_Speed; set => m_Speed = Math.Max(0, value); }
        public bool isLooping { get => m_Loop; set => m_Loop = value; }
        public bool canSetSkipOnDrop => true;
        public bool skipOnDrop { get => m_SkipOnDrop; set => m_SkipOnDrop = value; }
        public ulong frameCount => m_Clip != null ? m_Clip.m_FrameCount : 0;
        public float frameRate => m_Clip != null ? (float)m_Clip.m_FrameRate : 0;
        public double length => m_Clip != null ? m_Clip.m_Length : 0;
        public uint width => m_Clip != null ? m_Clip.m_Width : 0;
        public uint height => m_Clip != null ? m_Clip.m_Height : 0;
        public uint pixelAspectRatioNumerator => 1;
        public uint pixelAspectRatioDenominator => 1;
        public ushort audioTrackCount => 0;
        public VideoAudioOutputMode audioOutputMode { get => m_AudioOutput; set => m_AudioOutput = value; }

        public void Prepare()
        {
            if (m_Prepared || !Open()) return;
            ShowFrame(Math.Max(0, (long)Math.Floor(m_Time * frameRate)));
            m_Prepared = true;
            prepareCompleted?.Invoke(this);
        }

        public void Play()
        {
            Prepare();
            if (!m_Prepared) return;
            bool first = !m_Playing;
            m_Playing = true; m_Paused = false;
            if (!s_Active.Contains(this)) s_Active.Add(this);
            if (first) started?.Invoke(this);
        }

        public void Pause()
        {
            Prepare();
            if (!m_Prepared) return;
            m_Playing = true; m_Paused = true;
        }

        public void Stop()
        {
            m_Playing = m_Paused = false;
            m_Time = 0;
            Close();
        }

        public void StepForward()
        {
            Prepare();
            if (!m_Prepared || frameRate <= 0) return;
            m_Time = (m_Frame + 1) / (double)frameRate;
            ShowFrame(m_Frame + 1);
        }

        /// <summary>Update.VideoPlayerUpdate: playing players advance their clock and show the frame it reaches.</summary>
        internal static void TickAll(float dt)
        {
            foreach (var p in s_Active.ToArray())
            {
                if (p == null || p.m_Destroyed || !p.m_Playing) { if (p != null && p.m_Destroyed) p.Close(); s_Active.Remove(p); continue; }
                if (p.m_Paused || !p.isActiveAndEnabled) continue;
                p.Advance(dt);
            }
        }

        void Advance(float dt)
        {
            if (frameRate <= 0) return;
            m_Time += dt * m_Speed;
            if (length > 0 && m_Time >= length)
            {
                loopPointReached?.Invoke(this);
                if (!m_Loop) { m_Playing = false; m_Time = length; return; }
                m_Time %= length;
                Close(); Open();
            }
            ShowFrame((long)Math.Floor(m_Time * frameRate));
        }

        string File => m_Source == VideoSource.Url ? m_Url : m_Clip?.m_SourceFile;

        bool Open()
        {
            if (m_Decoder != null) return true;
            var file = File;
            if (string.IsNullOrEmpty(file) || !System.IO.File.Exists(file) || m_Target == null) return false;
            m_Target.EnsureBuffers();
            m_BufW = m_Target.m_RW; m_BufH = m_Target.m_RH;
            m_Buf = new byte[m_BufW * m_BufH * 4];
            var start = frameRate > 0 ? Math.Floor(m_Time * frameRate) / frameRate : 0;
            var psi = new ProcessStartInfo("ffmpeg", $"-v error -ss {start.ToString(CultureInfo.InvariantCulture)} -i \"{file}\" -an -vf scale={m_BufW}:{m_BufH},vflip -f rawvideo -pix_fmt rgba -")
            { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            try { m_Decoder = Process.Start(psi); }
            catch (Exception) { m_Decoder = null; return false; }
            s_Open.Add(this);
            if (!s_ExitHooked) { s_ExitHooked = true; AppDomain.CurrentDomain.ProcessExit += (_, _) => CloseAll(); }
            m_Decoder.ErrorDataReceived += (_, _) => { };
            m_Decoder.BeginErrorReadLine();
            m_Out = m_Decoder.StandardOutput.BaseStream;
            m_Frame = (long)Math.Round(start * frameRate) - 1;
            return true;
        }

        void Close()
        {
            m_Prepared = false;
            m_Frame = -1;
            if (m_Decoder == null) return;
            try { if (!m_Decoder.HasExited) m_Decoder.Kill(); } catch (Exception) { }
            m_Decoder.Dispose();
            m_Decoder = null; m_Out = null;
            s_Open.Remove(this);
        }

        /// <summary>End of play: every decoder is stopped and no player keeps playing.</summary>
        internal static void CloseAll()
        {
            foreach (var p in new List<VideoPlayer>(s_Open)) { p.m_Playing = p.m_Paused = false; p.Close(); }
            s_Open.Clear(); s_Active.Clear();
        }

        void ShowFrame(long target)
        {
            if (m_Out == null || target <= m_Frame) return;
            bool got = false;
            while (m_Frame < target)
            {
                if (!ReadFrame()) break;
                m_Frame++; got = true;
            }
            if (!got || m_Target == null) return;
            m_Target.EnsureBuffers();
            if (m_Target.m_RW != m_BufW || m_Target.m_RH != m_BufH) return;
            Buffer.BlockCopy(m_Buf, 0, m_Target.m_Color, 0, m_Buf.Length);
            if (!ReferenceEquals(m_Target.m_SurfColor, m_Target.m_Color) && m_Target.m_SS == 1) Buffer.BlockCopy(m_Buf, 0, m_Target.m_SurfColor, 0, m_Buf.Length);
            m_Target.m_RVersion++;
        }

        bool ReadFrame()
        {
            int read = 0;
            while (read < m_Buf.Length)
            {
                int n = m_Out.Read(m_Buf, read, m_Buf.Length - read);
                if (n <= 0) return false;
                read += n;
            }
            return true;
        }
    }
}
