using UnityEngine;
using YARG.Venue.Characters;

namespace YARG.Venue.Instruments
{
    public enum InstrumentMountKind
    {
        HandheldTorso,
        HandheldHand,
        StageFixed
    }

    public abstract class InstrumentAnchors : MonoBehaviour
    {
        public VenueCharacter.CharacterType Role;
        public InstrumentMountKind MountKind;
        public Transform MountPoint;
    }
}
