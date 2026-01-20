using UnityEngine;
using System.Collections.Generic;

namespace ThiccTapeman.Movement
{
    public class WallSlideZone : MonoBehaviour
    {
        public bool allowWallSlide = true;
    }

    public class WallSlideZoneTracker : MonoBehaviour
    {
        private readonly HashSet<WallSlideZone> activeZones = new HashSet<WallSlideZone>();

        public bool IsInWallSlideZone => activeZones.Count > 0;

        private void OnTriggerEnter2D(Collider2D other)
        {
            WallSlideZone zone = other.GetComponent<WallSlideZone>();
            if (zone == null)
            {
                zone = other.GetComponentInParent<WallSlideZone>();
            }

            if (zone == null || !zone.allowWallSlide) return;
            activeZones.Add(zone);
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
        }
    }
}
