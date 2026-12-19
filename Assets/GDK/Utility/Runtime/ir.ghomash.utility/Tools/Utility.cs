using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Ghomash.Utility
{
    internal static class InputCompat
    {
        public static Vector3 MousePosition
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return UnityEngine.InputSystem.Mouse.current == null ? Vector3.zero : (Vector3)UnityEngine.InputSystem.Mouse.current.position.ReadValue();
#else
                return Input.mousePosition;
#endif
            }
        }
    }

    public static class Utility
    {
        public static TSource Random<TSource>(this TSource[] source) => source[UnityEngine.Random.Range(0, source.Length)];
        public static TSource Random<TSource>(this TSource[] source,int max , int min = 0) => source[UnityEngine.Random.Range(min, Mathf.Clamp(max,0, source.Length))];

        public static void AddExplosionForce(this Rigidbody2D rb, float explosionForce, Vector2 explosionPosition, float explosionRadius, float upwardsModifier = 0.0F, ForceMode2D mode = ForceMode2D.Force)
        {
            var explosionDir = rb.position - explosionPosition;
            var explosionDistance = explosionDir.magnitude;

            // Normalize without computing magnitude again
            if (upwardsModifier == 0)
                explosionDir /= explosionDistance;
            else
            {
                // From Rigidbody.AddExplosionForce doc:
                // If you pass a non-zero value for the upwardsModifier parameter, the direction
                // will be modified by subtracting that value from the Y component of the centre point.
                explosionDir.y += upwardsModifier;
                explosionDir.Normalize();
            }
            //var factor = (explosionRadius - explosionDistance);
            var factor = (explosionRadius * explosionRadius - explosionDistance * explosionDistance);

            rb.AddForce(Mathf.Lerp(0, explosionForce, factor) * explosionDir, mode);
        }

        public static void AddExplosionForceLinear(this Rigidbody2D rb, float explosionForce, Vector2 explosionPosition, float explosionRadius, float upwardsModifier = 0.0F, ForceMode2D mode = ForceMode2D.Force)
        {
            var explosionDir = rb.position - explosionPosition;
            var explosionDistance = explosionDir.magnitude;

            // Normalize without computing magnitude again
            if (upwardsModifier == 0)
                explosionDir /= explosionDistance;
            else
            {
                // From Rigidbody.AddExplosionForce doc:
                // If you pass a non-zero value for the upwardsModifier parameter, the direction
                // will be modified by subtracting that value from the Y component of the centre point.
                explosionDir.y += upwardsModifier;
                explosionDir.Normalize();
            }
            var factor = (explosionRadius - explosionDistance);
            //var factor = (explosionRadius * explosionRadius - explosionDistance * explosionDistance);

            rb.AddForce(Mathf.Lerp(0, explosionForce, factor) * explosionDir, mode);
        }

        public static List<int> RandomGeneratorWithoutRepetition(int minInclusive, int maxExclusive, int count)
        {
            if (minInclusive >= maxExclusive)
                throw new System.Exception("minInclusive >= maxExclusive");
            if (count > maxExclusive - minInclusive)
                throw new System.Exception("count > maxExclusive - minInclusive");

            //if(count < (maxExclusive - minInclusive) / 2f)
            //{
                var random = new System.Random();
                List<int> listNumbers = new List<int>();
                int number;
                for (int i = 0; i < count; i++)
                {
                    do
                    {
                        number = random.Next(minInclusive, maxExclusive);
                    } while (listNumbers.Contains(number));
                    listNumbers.Add(number);
                }

                return listNumbers;
            //}

            ////Another approach is to create a list of possible numbers, and remove numbers that you pick from the list:  result is sortedList
            //else
            //{
            //    var random = new System.Random();

            //    List<int> possible = Enumerable.Range(minInclusive, maxExclusive).ToList();
            //    List<int> listNumbers = new List<int>();
            //    for (int i = 0; i < count; i++)
            //    {
            //        int index = random.Next(0, possible.Count);
            //        listNumbers.Add(possible[index]);
            //        possible.RemoveAt(index);
            //    }

            //    return listNumbers;
            //}

        }

        //TODO: Create Ienumorable Mode
        public static List<int> RandomGeneratorWithoutRepetitionWithHashSet(int minInclusive, int maxExclusive, int count)
        {
            var random = new System.Random();
            HashSet<int> randomNumbers = new HashSet<int>();

            for (int i = 0; i < count; i++)
                while (!randomNumbers.Add(random.Next(minInclusive, maxExclusive))) ;

            return randomNumbers.ToList();
        }

        #region Vector
        public static Vector3 ToXY(ref this Vector3 vec)
        {
            vec.z = 0;
            return vec;
        }

        public static Vector3 Scale(ref this Vector3 vec , Vector3 scale)
        {
            vec.x *= scale.x;
            vec.y *= scale.y;
            vec.z *= scale.z;
            return vec;
        }

        public static Vector3 Scale(ref this Vector3 vec, float x = 1, float y = 1, float z = 1)
        {
            vec.x *= x;
            vec.y *= y;
            vec.z *= z;
            return vec;
        }

        public static Vector3 SetX(ref this Vector3 vec, float value)
        {
            vec.x = value;
            return vec;
        }

        public static Vector3 SetY(ref this Vector3 vec, float value)
        {
            vec.y = value;
            return vec;
        }

        public static Vector3 SetZ(ref this Vector3 vec, float value)
        {
            vec.z = value;
            return vec;
        }
        #endregion

        #region Camera
        public static Vector3 GetMouseWorldPosition(this Camera camera) => camera.ScreenToWorldPoint(InputCompat.MousePosition);
        public static Vector2 GetMouseWorldPosition2D(this Camera camera) => camera.ScreenToWorldPoint((Vector2)InputCompat.MousePosition);
        public static Vector3 GetMouseWorldPositionXY(this Camera camera) 
        {
            var result = camera.ScreenToWorldPoint(InputCompat.MousePosition);
            result.z = 0; 
            return result; 
        }
        #endregion
    }

    #region JsonUtility
    [System.Serializable]
    public class WrapperList<T>
    {
        public List<T> objects;
    }

    [System.Serializable]
    public class WrapperArray<T>
    {
        public T[] objects;
    }
    #endregion

    public interface ILoadable<T>
    {
        public T data { get; }
        public T GetData();
        public void SetData(T data);
    }

}