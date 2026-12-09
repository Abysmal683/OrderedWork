using System;
using Verse;

namespace OrderedWork.Services
{
    internal readonly struct CleanupDestination : IEquatable<CleanupDestination>
    {
        internal CleanupDestination(IntVec3 cell, Thing? container)
        {
            Cell = cell;
            Container = container;
        }

        internal IntVec3 Cell { get; }
        internal Thing? Container { get; }

        public bool Equals(CleanupDestination other)
        {
            return Cell == other.Cell
                && ReferenceEquals(Container, other.Container);
        }

        public override bool Equals(object? obj)
        {
            return obj is CleanupDestination other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (Cell.GetHashCode() * 397)
                    ^ (Container != null ? Container.thingIDNumber : 0);
            }
        }
    }
}
