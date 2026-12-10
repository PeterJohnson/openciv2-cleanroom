using System.Globalization;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

internal static class UnitActionText
{
    internal static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    internal static string Read(OperationContext context, UnitActionTextKind kind, string stock, UnitActionTextValues? values = null)
        => Read(context.UnitActionText, kind, stock, values);
    internal static string Read(Func<UnitActionTextKind, UnitActionTextValues, string>? reader, UnitActionTextKind kind, string stock, UnitActionTextValues? values = null)
        => reader is not null ? reader(kind, values ?? new()) : stock;
    internal static string Role(Func<UnitActionTextKind, UnitActionTextValues, string>? reader, RuleRole role)
    {
        if (reader is null)
        {
            return role.ToString();
        }

        return Read(reader, role switch
        {
            RuleRole.Attack => UnitActionTextKind.RoleAttack,
            RuleRole.Defend => UnitActionTextKind.RoleDefend,
            RuleRole.NavalSuperiority => UnitActionTextKind.RoleNavalSuperiority,
            RuleRole.AirSuperiority => UnitActionTextKind.RoleAirSuperiority,
            RuleRole.SeaTransport => UnitActionTextKind.RoleSeaTransport,
            RuleRole.Settle => UnitActionTextKind.RoleSettle,
            RuleRole.Diplomacy => UnitActionTextKind.RoleDiplomacy,
            RuleRole.Trade => UnitActionTextKind.RoleTrade,
            _ => throw new ArgumentOutOfRangeException(nameof(role))
        }, role.ToString());
    }
    internal static string WorkLabel(Func<UnitActionTextKind, UnitActionTextValues, string>? reader, UnitOrder order, string stock)
    {
        if (reader is null)
        {
            return stock;
        }

        return Read(reader, order switch
        {
            UnitOrder.Road => UnitActionTextKind.WorkLabelRoad,
            UnitOrder.Irrigate => UnitActionTextKind.WorkLabelIrrigate,
            UnitOrder.Mine => UnitActionTextKind.WorkLabelMine,
            UnitOrder.Fortress => UnitActionTextKind.WorkLabelFortress,
            UnitOrder.Airbase => UnitActionTextKind.WorkLabelAirbase,
            UnitOrder.Transform => UnitActionTextKind.WorkLabelTransform,
            UnitOrder.Clean => UnitActionTextKind.WorkLabelClean,
            _ => throw new ArgumentOutOfRangeException(nameof(order))
        }, stock);
    }
}
