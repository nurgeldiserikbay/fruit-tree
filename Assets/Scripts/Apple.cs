using System;
using System.Collections;
using UnityEngine;

namespace FruitTree
{
    [RequireComponent(typeof(Collider))]
    public sealed class Apple : MonoBehaviour
    {
        public event Action<Apple> Harvested;
        public bool IsHarvested { get; private set; }
        public string StableFruitId { get; private set; }

        public void Initialize(int index)
        {
            StableFruitId = "fruit_" + index.ToString("D4");
            // AddComponent<Apple>() invokes Awake before the tree generator
            // finishes registering the fruit. Capture its configured position
            // here, after the generator sets local position, scale and rotation.
            CaptureRestPose();
        }

        public void RestorePicked()
        {
            StopAllCoroutines();
            IsHarvested = true;
            GetComponent<Collider>().enabled = false;
            gameObject.SetActive(false);
        }
        private Vector3 originalPosition;
        private Vector3 originalScale;
        private Quaternion originalRotation;

        private void Awake()
        {
            CaptureRestPose();
        }

        private void CaptureRestPose()
        {
            originalPosition = transform.localPosition;
            originalScale = transform.localScale;
            originalRotation = transform.localRotation;
        }

        public void ResetApple()
        {
            StopAllCoroutines();
            transform.localPosition = originalPosition;
            transform.localRotation = originalRotation;
            transform.localScale = originalScale;
            gameObject.SetActive(true);
            GetComponent<Collider>().enabled = true;
            IsHarvested = false;
        }

        /// <summary>
        /// A new harvest round is already saved before this visual transition.
        /// Collider stays disabled until the fruit reaches its full size.
        /// </summary>
        public void BeginRebloom()
        {
            ResetApple();
            GetComponent<Collider>().enabled = false;
            transform.localScale = Vector3.zero;
        }

        public void GrowRebloom(float progress)
        {
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress));
            transform.localScale = originalScale * t;
            if (t >= 1f)
                GetComponent<Collider>().enabled = true;
        }

        public void Pick()
        {
            // Harvesting is disallowed while a newly blossomed fruit is growing.
            // Guard the public method as well as the physics raycast pathway.
            if (IsHarvested || !gameObject.activeInHierarchy ||
                !GetComponent<Collider>().enabled) return;
            IsHarvested = true;
            GetComponent<Collider>().enabled = false;
            Harvested?.Invoke(this);
            StartCoroutine(PickAnimation());
        }

        private IEnumerator PickAnimation()
        {
            HarvestBasket basket = HarvestBasket.Active;
            if (basket != null && basket.TryCatch(this, out Vector3 landing, out Quaternion rest))
            {
                yield return FlyToBasket(basket, landing, rest);
                yield break;
            }
            Vector3 startScale = transform.localScale;
            Vector3 startPosition = transform.localPosition;
            float duration = .18f;
            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                float alpha = Mathf.Clamp01(t / duration);
                transform.localScale = startScale * (1f - .88f * alpha);
                transform.localPosition = startPosition + Vector3.up * (.14f * alpha);
                yield return null;
            }
            gameObject.SetActive(false);
        }

        /// <summary>Seconds a fruit takes to fall into the basket from this far away.</summary>
        public static float FlightSeconds(float metres) => Mathf.Clamp(.42f + metres * .11f, .45f, .85f);

        /// <summary>A small lift as the stem lets go, then a soft arc down into the basket.</summary>
        private IEnumerator FlyToBasket(HarvestBasket basket, Vector3 landing, Quaternion rest)
        {
            Vector3 start = transform.position;
            const float lift = .1f;
            for (float t = 0f; t < lift; t += Time.deltaTime)
            {
                transform.position = start + Vector3.up * (.045f * Mathf.Sin(t / lift * Mathf.PI * .5f));
                yield return null;
            }
            Vector3 from = transform.position;
            Quaternion turn = transform.rotation;
            float metres = Vector3.Distance(from, landing);
            float duration = FlightSeconds(metres), height = .16f + metres * .1f;
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                float a = t / duration;
                Vector3 p = Vector3.Lerp(from, landing, a);
                p.y += height * 4f * a * (1f - a);
                transform.position = p;
                transform.rotation = Quaternion.Slerp(turn, rest, a * a);
                yield return null;
            }
            transform.SetPositionAndRotation(landing, rest);
            if (basket == null || !basket.Land(this))
            {
                // Not a new top fruit: it settles in among the others.
                Vector3 size = transform.localScale;
                for (float t = 0f; t < .12f; t += Time.deltaTime)
                {
                    float a = t / .12f;
                    transform.localScale = size * (1f - .7f * a);
                    transform.position = landing + Vector3.down * (.03f * a);
                    yield return null;
                }
            }
            gameObject.SetActive(false);
        }
    }
}
