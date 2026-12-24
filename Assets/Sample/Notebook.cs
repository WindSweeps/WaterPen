using UnityEngine;

namespace WaterPen.Sample
{
    public sealed class Notebook : MonoBehaviour
    {
        public PenText pen;
        void OnGUI()
        {
            if (Event.current.type!=EventType.KeyDown) return;
            var key=Event.current.keyCode;
            if (key==KeyCode.Space)
            {
                if (pen.Clock>=pen.Duration) pen.Replay();
                else pen.Pause(pen.Playing);
            }
            if (key==KeyCode.R) pen.Replay();
            if (key==KeyCode.End) pen.Skip();
        }
    }
}
