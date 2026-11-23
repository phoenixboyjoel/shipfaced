using NUnit.Framework;

public class SmokeTests
{
    [Test] public void SimAssemblyLoads() => Assert.AreEqual("Shipfaced.Sim", typeof(Shipfaced.Sim.SeaMath).Assembly.GetName().Name);
}
