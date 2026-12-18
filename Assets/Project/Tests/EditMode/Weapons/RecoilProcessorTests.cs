using NUnit.Framework;
using UnityEngine;
using CGD.Weapons;

namespace CGD.Tests
{
    // Held fire levels off around its caps instead of climbing forever, but keeps moving on
    // both axes there rather than going flat; the opening shot of a spray kicks hardest.
    public class RecoilProcessorTests
    {
        private const int   SprayLength = 200;
        private const int   PlateauFrom = 100;
        private const float Aimed       = 1f;

        private WeaponData _data;

        [SetUp]
        public void SetUp()
        {
            Random.InitState(1234);
            _data = ScriptableObject.CreateInstance<WeaponData>();
            _data.FireMode                       = FireMode.Auto;
            _data.RecoilScale                    = new Vector2(0.55f, 1.2f);
            _data.RecoilJitter                   = new Vector2(0.35f, 0.25f);
            _data.RecoilHorizontalBias           = 0.3f;
            _data.HorizontalDriftMode            = HorizontalDriftMode.OneWay;
            _data.MaxAccumulatedRecoil           = 14f;
            _data.MaxAccumulatedHorizontalRecoil = 7f;
            _data.AdsRecoilMultiplier            = 0.45f;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_data);

        [Test]
        public void HeldFireLevelsOffAroundTheVerticalCap()
        {
            Vector2[] aim = Spray(_data);
            float mean = Mean(aim, a => a.y);

            Assert.AreEqual(_data.MaxAccumulatedRecoil, mean, _data.MaxAccumulatedRecoil * 0.1f, "The spray didn't level off at its cap");
            for (int i = PlateauFrom; i < SprayLength; i++)
                Assert.Less(aim[i].y, _data.MaxAccumulatedRecoil * 1.25f, $"Shot {i} kept climbing past the cap");
        }

        [Test]
        public void ShotsKeepMovingVerticallyAtTheCap()
        {
            Vector2[] aim = Spray(_data);
            Assert.Greater(Spread(aim, a => a.y), 0.05f, "Every shot at the cap fired from the same height");
        }

        [Test]
        public void OneWayDriftSettlesAroundItsCapWithoutPinning()
        {
            Vector2[] aim = Spray(_data);

            Assert.AreEqual(_data.MaxAccumulatedHorizontalRecoil, Mean(aim, a => a.x), _data.MaxAccumulatedHorizontalRecoil * 0.15f);
            Assert.Greater(Spread(aim, a => a.x), 0.05f, "Sideways drift pinned at its cap");
        }

        [Test]
        public void AlternatingDriftSwingsBothWays()
        {
            _data.HorizontalDriftMode            = HorizontalDriftMode.Alternating;
            _data.MaxAccumulatedHorizontalRecoil = 2f;
            Vector2[] aim = Spray(_data);

            bool left = false, right = false;
            for (int i = PlateauFrom; i < SprayLength; i++)
            {
                left  |= aim[i].x < 0f;
                right |= aim[i].x > 0f;
            }
            Assert.IsTrue(left && right, "Alternating drift stopped swinging");
        }

        [Test]
        public void FullSoftCapStartIsAHardCap()
        {
            _data.RecoilSoftCapStart = 1f;
            Vector2[] aim = Spray(_data);

            for (int i = PlateauFrom; i < SprayLength; i++)
                Assert.AreEqual(_data.MaxAccumulatedRecoil, aim[i].y, 1e-3f);
        }

        [Test]
        public void FirstShotOfASprayKicksHarder()
        {
            WithoutRandomnessOrHeat();
            var recoil = Configured();

            float first  = recoil.Fire(Aimed).VertKick;
            float second = recoil.Fire(Aimed).VertKick;
            Assert.AreEqual(second * _data.FirstShotRecoilMultiplier, first, 1e-4f);
        }

        [Test]
        public void ReleasingTheTriggerRearmsTheFirstShotKick()
        {
            WithoutRandomnessOrHeat();
            var recoil = Configured();
            float first = recoil.Fire(Aimed).VertKick;
            recoil.Tick(0.1f, true, 1f);

            recoil.Tick(0.1f, false, 1f);
            Assert.AreEqual(first, recoil.Fire(Aimed).VertKick, 1e-4f);
        }

        [Test]
        public void SemiAutoShotsGetNoFirstShotKick()
        {
            WithoutRandomnessOrHeat();
            _data.FireMode = FireMode.Semi;
            var recoil = Configured();

            Assert.AreEqual(_data.RecoilScale.y * _data.AdsRecoilMultiplier, recoil.Fire(Aimed).VertKick, 1e-4f);
        }

        private void WithoutRandomnessOrHeat()
        {
            _data.RecoilJitter      = Vector2.zero;
            _data.RecoilHeatPerShot = 0f;
        }

        private RecoilProcessor Configured()
        {
            var recoil = new RecoilProcessor();
            recoil.Configure(_data);
            return recoil;
        }

        // The recoil offset each shot of one held spray fires from, with the spring's settle
        // fully applied between shots, as it is by the time the next round is ready.
        private static Vector2[] Spray(WeaponData data)
        {
            var recoil = new RecoilProcessor();
            recoil.Configure(data);
            var aim = new Vector2[SprayLength];
            Vector2 offset = Vector2.zero;

            for (int i = 0; i < SprayLength; i++)
            {
                aim[i] = offset;
                RecoilShot shot = recoil.Fire(Aimed);
                offset += new Vector2(shot.HorizKick, shot.VertKick);
                offset -= recoil.Tick(0.05f, true, 1f);
            }
            return aim;
        }

        private static float Mean(Vector2[] aim, System.Func<Vector2, float> axis)
        {
            float sum = 0f;
            for (int i = PlateauFrom; i < SprayLength; i++) sum += axis(aim[i]);
            return sum / (SprayLength - PlateauFrom);
        }

        private static float Spread(Vector2[] aim, System.Func<Vector2, float> axis)
        {
            float mean = Mean(aim, axis), sq = 0f;
            for (int i = PlateauFrom; i < SprayLength; i++) sq += (axis(aim[i]) - mean) * (axis(aim[i]) - mean);
            return Mathf.Sqrt(sq / (SprayLength - PlateauFrom));
        }
    }
}
