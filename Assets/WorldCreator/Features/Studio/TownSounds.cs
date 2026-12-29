using System.Collections.Generic;
using UnityEngine;
using WorldCreator.Core;
using WorldCreator.Sound;
using WorldCreator.Town;

namespace WorldCreator.Studio
{
    /// <summary>
    /// What the town itself sounds like: a soft plop as houses grow (higher up, higher note), a lower
    /// one as they go, a far bell now and then, a few birds, and faint chimes when a house is near.
    /// </summary>
    internal sealed class TownSounds
    {
        private readonly Soundscape sound;
        private readonly Dictionary<string, Vector3> houses = new Dictionary<string, Vector3>();
        private readonly List<(float at, AudioClip clip, float volume, float side, float far)> queue =
            new List<(float, AudioClip, float, float, float)>();
        private readonly Dictionary<int, AudioClip> plops = new Dictionary<int, AudioClip>();
        private readonly AudioClip[] bells, chimes;
        private readonly System.Random random = new System.Random(3);
        private float nextBell, nextBird, nextChime, nextPlop;

        public TownSounds(Soundscape sound)
        {
            this.sound = sound;
            bells = new[] { Synth.Bell(5), Synth.Bell(8) };
            chimes = new[] { Synth.Chime(15), Synth.Chime(16), Synth.Chime(17), Synth.Chime(18), Synth.Chime(20) };
            nextBell = Time.time + 14f;
            nextBird = Time.time + 5f;
        }

        /// <param name="quietly">The town was only loaded: nothing to hear.</param>
        public void Changed(IReadOnlyList<Part> parts, bool quietly)
        {
            var now = new Dictionary<string, Vector3>();
            foreach (Part part in parts)
                if (part.Kind == PartKind.Wall)
                {
                    Prim p = part.Prims[0];
                    now[part.Id] = new Vector3(p.X + Config.OriginX, p.Y + Config.OriginY, p.Z + Config.OriginZ);
                }
            int grown = 0, gone = 0;
            float high = 0f, low = 0f;
            foreach (var house in now)
                if (!houses.ContainsKey(house.Key))
                {
                    grown++;
                    high += house.Value.y;
                }
            foreach (var house in houses)
                if (!now.ContainsKey(house.Key))
                {
                    gone++;
                    low += house.Value.y;
                }
            houses.Clear();
            foreach (var house in now) houses.Add(house.Key, house.Value);
            if (quietly) return;
            // Houses reshape as you draw; only what is new on balance is worth hearing.
            if (grown > gone) Plops(grown - gone, 10 + Mathf.Clamp(Mathf.RoundToInt(high / grown / 2f), -3, 6), 0.2f);
            else if (gone > grown) Plops(gone - grown, 4 + Mathf.Clamp(Mathf.RoundToInt(low / gone / 3f), -2, 2), 0.22f);
        }

        /// <summary>Many at once stay soft: a few little plops in a row, never one loud one.</summary>
        private void Plops(int count, int degree, float volume)
        {
            float at = Mathf.Max(Time.time, nextPlop);
            if (at > Time.time + 0.25f) return;
            for (int n = 0; n < Mathf.Min(count, 3); n++)
            {
                int note = degree + (n == 0 ? random.Next(2) : random.Next(-2, 3));
                if (!plops.TryGetValue(note, out AudioClip clip)) plops[note] = clip = Synth.Plop(Synth.Note(note));
                queue.Add((at, clip, volume * (1f - n * 0.3f), (float)random.NextDouble() * 0.6f - 0.3f, 0f));
                at += 0.07f + (float)random.NextDouble() * 0.05f;
            }
            nextPlop = at + 0.06f;
        }

        public void Tick(Vector3 listener, bool walking)
        {
            float time = Time.time;
            for (int i = queue.Count - 1; i >= 0; i--)
            {
                if (queue[i].at > time) continue;
                sound.Play(queue[i].clip, queue[i].volume, 1f, queue[i].side, Soundscape.Layer.Effects, queue[i].far);
                queue.RemoveAt(i);
            }
            if (houses.Count == 0) return;
            if (time >= nextBird)
            {
                sound.Bird();
                nextBird = time + Between(8f, 22f);
            }
            if (time >= nextBell)
            {
                AudioClip bell = bells[random.Next(bells.Length)];
                float side = Between(-0.6f, 0.6f);
                for (int n = 0; n < 3; n++) queue.Add((time + n * 2.6f, bell, 0.09f - n * 0.015f, side, 0.75f));
                nextBell = time + Between(45f, 100f);
            }
            if (!walking || time < nextChime) return;
            nextChime = time + 2f;
            if (!Near(listener, 2.5f)) return;
            float from = Between(-0.7f, 0.7f), at = time;
            for (int n = random.Next(2, 5); n > 0; n--)
            {
                queue.Add((at, chimes[random.Next(chimes.Length)], Between(0.025f, 0.05f), from, 0.2f));
                at += Between(0.15f, 0.6f);
            }
            nextChime = time + Between(7f, 16f);
        }

        private bool Near(Vector3 point, float distance)
        {
            foreach (Vector3 house in houses.Values)
                if ((house - point).sqrMagnitude < distance * distance)
                    return true;
            return false;
        }

        private float Between(float a, float b) => a + (float)random.NextDouble() * (b - a);
    }
}
