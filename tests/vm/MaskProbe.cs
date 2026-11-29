using System;
using KeyboardLock;

// Called in the disposable hosted runner after loading the driver services.
// Use an empty slot, so probing the mask does not intercept a live keyboard.
internal static class MaskProbe
{
    public static int Main()
    {
        if (Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT") != "github-hosted") return 2;
        using (var driver = new Driver())
        {
            for (int n = 1; n <= 10; n++)
            {
                if (driver.HardwareId(n) != "") continue;
                driver.Filter(n, true);
                Console.WriteLine("Requested 0x{0:X4}; read back 0x{1:X4}", Driver.KeyboardMask, driver.Mask(n));
                driver.Filter(n, false);
                Console.WriteLine("After clearing: 0x{0:X4}", driver.Mask(n));
                return 0;
            }
        }
        return 1;
    }
}
