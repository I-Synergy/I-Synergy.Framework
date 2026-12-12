using ISynergy.Framework.EventSourcing.Events;

// Events that exist only to exercise the assembly scan of AddEventSourcingEntityFramework: a global-namespace type, whose
// full name equals its short name, and two types that share a short name.
internal record GlobalNamespaceScanEvent(Guid Id) : DomainEventBase;

namespace ISynergy.Framework.EventSourcing.EntityFramework.TestDoubles.ScanA
{
    internal record SharedShortNameEvent(Guid Id) : DomainEventBase;
}

namespace ISynergy.Framework.EventSourcing.EntityFramework.TestDoubles.ScanB
{
    internal record SharedShortNameEvent(Guid Id) : DomainEventBase;
}
