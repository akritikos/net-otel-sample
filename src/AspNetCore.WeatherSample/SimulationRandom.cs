namespace Kritikos.AspNetCore.WeatherSample;

using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

/// <summary>Draws repeatable random numbers for the simulated weather models.</summary>
public sealed class SimulationRandom
{
  /// <summary>The seeded generator.</summary>
  private readonly Random random;

  /// <summary>Initializes a new instance of the <see cref="SimulationRandom"/> class.</summary>
  /// <param name="random">The seeded generator.</param>
  private SimulationRandom(Random random) => this.random = random;

  /// <summary>Creates a random source whose sequence depends only on the key.</summary>
  /// <param name="key">Text that identifies the simulated scenario.</param>
  /// <returns>A random source that yields the same sequence for the same key in every process.</returns>
  /// <remarks>
  /// <see cref="string.GetHashCode()"/> differs between processes, so the seed comes from the key's SHA-256 hash.
  /// </remarks>
  public static SimulationRandom Create(string key)
  {
    ArgumentNullException.ThrowIfNull(key);
    var hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
    return new SimulationRandom(new Random(BinaryPrimitives.ReadInt32LittleEndian(hash)));
  }

  /// <summary>Draws a value that is at least 0 and less than 1.</summary>
  /// <returns>A uniformly distributed value.</returns>
  public double NextDouble()
  {
#pragma warning disable CA5394 // The models only simulate weather; nothing they draw needs unpredictable numbers.
    return random.NextDouble();
#pragma warning restore CA5394
  }

  /// <summary>Draws a value from the standard normal distribution with the Box-Muller transform.</summary>
  /// <returns>A normally distributed value with mean 0 and standard deviation 1.</returns>
  public double NextGaussian() => Math.Sqrt(-2 * Math.Log(1 - NextDouble())) * Math.Cos(2 * Math.PI * NextDouble());
}
