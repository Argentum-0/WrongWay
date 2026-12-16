using UnityEngine;

namespace WrongWay
{
    public sealed class MenuForest : MonoBehaviour
    {
        public Transform road;
        private Forest forest;

        private void Awake() => forest = new Forest(transform, road.lossyScale.x * .5f);
        private void OnDestroy() => forest?.Dispose();
    }
}
