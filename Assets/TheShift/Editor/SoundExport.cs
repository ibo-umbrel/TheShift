using System;
using System.IO;
using TheShift.Audio;
using UnityEditor;
using UnityEngine;

namespace TheShift.EditorTools
{
    /// <summary>
    /// Writes every synthesised sound to 16-bit WAV files for listening and analysis outside the game.
    /// Batch mode: -executeMethod TheShift.EditorTools.SoundExport.ExportAll [-soundOut folder]
    /// </summary>
    public static class SoundExport
    {
        public const string DefaultFolder = "Builds/Sounds";

        [MenuItem("The Shift/Export sounds")]
        public static void ExportAll()
        {
            string folder = DefaultFolder;
            string[] args = System.Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-soundOut");
            if (index >= 0 && index + 1 < args.Length)
            {
                folder = args[index + 1];
            }
            Directory.CreateDirectory(folder);
            SoundBank.Build();
            int written = 0;
            foreach (SoundId id in Enum.GetValues(typeof(SoundId)))
            {
                AudioClip first = SoundBank.Get(id, 0);
                for (int variant = 0; variant < 8; variant++)
                {
                    AudioClip clip = SoundBank.Get(id, variant);
                    if (clip == null || (variant > 0 && clip == first))
                    {
                        break;
                    }
                    WriteWav(Path.Combine(folder, $"{id}_{variant}.wav"), clip);
                    written++;
                }
            }
            Debug.Log($"[TheShift] Exported {written} sounds to {Path.GetFullPath(folder)}");
        }

        private static void WriteWav(string path, AudioClip clip)
        {
            var samples = new float[clip.samples * clip.channels];
            clip.GetData(samples, 0);
            using (var writer = new BinaryWriter(File.Create(path)))
            {
                int dataBytes = samples.Length * 2;
                writer.Write(new[] { 'R', 'I', 'F', 'F' });
                writer.Write(36 + dataBytes);
                writer.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)clip.channels);
                writer.Write(clip.frequency);
                writer.Write(clip.frequency * clip.channels * 2);
                writer.Write((short)(clip.channels * 2));
                writer.Write((short)16);
                writer.Write(new[] { 'd', 'a', 't', 'a' });
                writer.Write(dataBytes);
                foreach (float s in samples)
                {
                    writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(s * 32767f), -32768, 32767));
                }
            }
        }
    }
}
