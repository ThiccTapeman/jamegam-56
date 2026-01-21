using System.Collections.Generic;
using UnityEngine;

namespace ThiccTapeman.Movement
{
    public class WallSlideZoneTracker : MonoBehaviour
    {
        private readonly HashSet<WallSlideZone> activeZones = new HashSet<WallSlideZone>();
        private readonly HashSet<WallSlideZone> blockingZones = new HashSet<WallSlideZone>();

        public bool IsInWallSlideZone => activeZones.Count > 0;
        public bool CanWallSlide => activeZones.Count > 0 && blockingZones.Count == 0;

        private void OnTriggerEnter2D(Collider2D other)
        {
            WallSlideZone zone = other.GetComponent<WallSlideZone>();
            if (zone == null)
            {
                zone = other.GetComponentInParent<WallSlideZone>();
            }

            if (zone == null) return;

            if (zone.allowWallSlide)
            {
                activeZones.Add(zone);
            }
            else
            {
                blockingZones.Add(zone);
            }
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            WallSlideZone zone = other.GetComponent<WallSlideZone>();
            if (zone == null)
            {
                zone = other.GetComponentInParent<WallSlideZone>();
            }

            if (zone == null) return;
            activeZones.Remove(zone);
            blockingZones.Remove(zone);
        }
    }
}
