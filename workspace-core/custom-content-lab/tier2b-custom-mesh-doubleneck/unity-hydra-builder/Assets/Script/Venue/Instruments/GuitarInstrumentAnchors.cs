using UnityEngine;

namespace YARG.Venue.Instruments
{
    public class GuitarInstrumentAnchors : InstrumentAnchors
    {
        public Transform Fret1;
        public Transform Fret20;
        public bool UseLogarithmicFretSpacing = true;
        public Transform StrumTarget;
        public float StrumArcAmplitude = 0.055f;
        public Transform LeftElbowHint;
        public Transform RightElbowHint;
        public Transform CloseupLookAt;
        public Transform CloseupFollow;
        public float ReferenceTorsoHeight;
        public const float DefaultReferenceTorsoHeight = 0.35f;
        public const float DefaultReferencePalmLength = 0.085f;
        public float ReferencePalmLength = DefaultReferencePalmLength;
    }
}
