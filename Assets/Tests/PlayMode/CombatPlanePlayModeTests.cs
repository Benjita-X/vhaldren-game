using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Vhaldren.Gameplay.Combat;

namespace Vhaldren.Tests
{
    /// <summary>
    /// Combate en plano: el apuntado encuentra enemigos en otro relieve que estan en la
    /// linea de tiro vista desde arriba, pero no a traves de paredes.
    /// </summary>
    public sealed class CombatPlanePlayModeTests
    {
        private GameObject root;

        [TearDown]
        public void TearDown()
        {
            if (root != null)
                Object.Destroy(root);
        }

        private GameObject Enemy(Vector3 position)
        {
            GameObject enemy = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            enemy.name = "Enemigo";
            enemy.transform.SetParent(root.transform, false);
            enemy.transform.position = position;
            enemy.AddComponent<CombatHealth>();
            return enemy;
        }

        private GameObject Wall(Vector3 position, Vector3 scale)
        {
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Pared";
            wall.transform.SetParent(root.transform, false);
            wall.transform.position = position;
            wall.transform.localScale = scale;
            return wall;
        }

        [UnityTest]
        public IEnumerator FindsEnemyBelowAndAboveTheShooter()
        {
            root = new GameObject("CombatPlaneTest");
            Vector3 origin = new Vector3(0f, 3.65f, 0f);
            GameObject below = Enemy(new Vector3(0f, 1f, 8f));
            yield return new WaitForFixedUpdate();
            Physics.SyncTransforms();

            Assert.IsTrue(CombatPlane.TryFindTarget(origin, Vector3.forward, 20f, 0.3f,
                CombatPlane.DefaultVerticalReach, Physics.DefaultRaycastLayers, null, null,
                out CombatPlane.Target target), "El enemigo 2,6 m mas abajo deberia ser objetivo");
            Assert.AreSame(below.GetComponent<CombatHealth>(), target.Health);
            Assert.Less(target.AimPoint.y, origin.y, "El tiro debe inclinarse hacia abajo");

            Object.Destroy(below);
            GameObject above = Enemy(new Vector3(0f, 6f, 8f));
            yield return new WaitForFixedUpdate();
            Physics.SyncTransforms();
            Assert.IsTrue(CombatPlane.TryFindTarget(origin, Vector3.forward, 20f, 0.3f,
                CombatPlane.DefaultVerticalReach, Physics.DefaultRaycastLayers, null, null,
                out target), "El enemigo mas arriba deberia ser objetivo");
            Assert.AreSame(above.GetComponent<CombatHealth>(), target.Health);
        }

        [UnityTest]
        public IEnumerator DoesNotTargetThroughAWall()
        {
            root = new GameObject("CombatPlaneTest");
            Enemy(new Vector3(0f, 1f, 8f));
            Wall(new Vector3(0f, 3f, 4f), new Vector3(4f, 8f, 0.5f));
            yield return new WaitForFixedUpdate();
            Physics.SyncTransforms();

            Assert.IsFalse(CombatPlane.TryFindTarget(new Vector3(0f, 3.65f, 0f), Vector3.forward, 20f,
                0.3f, CombatPlane.DefaultVerticalReach, Physics.DefaultRaycastLayers, null, null, out _));
        }

        [Test]
        public void LockedTargetIsNotLiftedLikeAGroundPoint()
        {
            Vector3 origin = new Vector3(0f, 3.65f, 0f);
            Vector3 chest = new Vector3(0f, 1.5f, 10f);
            Vector3 lifted = Vhaldren.Gameplay.Player.LocalPlayerShooter.BallisticDirection(
                origin, chest, 40f, 1f, Vector3.forward);
            Vector3 locked = Vhaldren.Gameplay.Player.LocalPlayerShooter.BallisticDirection(
                origin, chest, 40f, 1f, Vector3.forward, false);
            Assert.Less(locked.y, lifted.y, "Un objetivo fijado debe apuntarse a su cuerpo, no por encima");
        }
    }
}

