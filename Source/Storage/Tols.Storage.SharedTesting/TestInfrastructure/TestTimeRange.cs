namespace Tols.Storage.SharedTesting.TestInfrastructure;

public class TestTimeRange
{
    private readonly long _minTicks;
    private readonly long _ticksScale;
    private readonly double _chanceOfZeroWait;

    public TestTimeRange(
        double chanceOfZeroWait,
        TimeSpan minValue,
        TimeSpan maxValue)
    {
        _minTicks = minValue.Ticks;
        _ticksScale = maxValue.Ticks - minValue.Ticks;
        _chanceOfZeroWait = chanceOfZeroWait;
    }

    public TimeSpan Generate(Random random)
    {
        if (_chanceOfZeroWait > 0)
        {
            var chance = random.NextDouble();

            if (chance < _chanceOfZeroWait)
            {
                return TimeSpan.Zero;
            }
        }

        var randomValue = random.NextDouble();

        var ticks = _minTicks + (long)(randomValue * _ticksScale);
        
        return TimeSpan.FromTicks(ticks);
    }
}
