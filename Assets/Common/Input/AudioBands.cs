using Lasp;
using UnityEngine;

namespace Sturm.Common {

public sealed class AudioBands : MonoBehaviour
{
    [SerializeField] AudioLevelTracker _low = null;
    [SerializeField] AudioLevelTracker _mid = null;
    [SerializeField] AudioLevelTracker _high = null;

    public Vector3 Levels => new(_low.normalizedLevel, _mid.normalizedLevel, _high.normalizedLevel);
}

} // namespace Sturm.Common
