using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System;
using UnityEngine.Events;

namespace Ghomash.Utility
{
    [RequireComponent(typeof(Collider2D))]
    public class Collistion2DEventHandler : MonoBehaviour
    {
        //public new Collider2D collider { get; private set; }
        public UnityEvent<Collision2D> onCollisionEnter2D;
        public UnityEvent<Collision2D> onCollisionStay2D;
        public UnityEvent<Collision2D> onCollisionExit2D;


        private void OnCollisionEnter2D(Collision2D collision) => onCollisionEnter2D?.Invoke(collision);
        private void OnCollisionStay2D(Collision2D collision) => onCollisionStay2D?.Invoke(collision);
        private void OnCollisionExit2D(Collision2D collision) => onCollisionExit2D?.Invoke(collision);

    }
}