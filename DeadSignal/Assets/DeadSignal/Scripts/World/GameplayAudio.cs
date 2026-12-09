using UnityEngine;

namespace DeadSignal
{
    internal static class GameplayAudio
    {
        private static AudioClip[] donations, interactions;
        private static AudioClip storyDonation;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            donations = null;
            interactions = null;
            storyDonation = null;
        }

        internal static AudioClip[] Load(string category) =>
            Resources.LoadAll<AudioClip>("GameplayAudio/" + category);

        internal static AudioClip LoadClip(string name) =>
            Resources.Load<AudioClip>("GameplayAudio/" + name);

        internal static AudioClip Pick(AudioClip[] clips) =>
            clips.Length == 0 ? null : clips[Random.Range(0, clips.Length)];

        internal static AudioClip Interaction() => Pick(interactions ??= Load("Interaction"));

        internal static AudioClip Donation(bool story, AudioClip fallback)
        {
            if (story)
            {
                storyDonation ??= Resources.Load<AudioClip>("GameplayAudio/Donation/Donation02");
                return storyDonation != null ? storyDonation : fallback;
            }

            var clip = Pick(donations ??= Load("Donation"));
            return clip != null ? clip : fallback;
        }
    }
}
