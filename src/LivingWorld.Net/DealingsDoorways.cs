using LivingWorld.Sim;
namespace LivingWorld.Net;

// Doors that are opened and shut by hand: those of what players have built, those of villagers' homes, and those of inns, chapels, barns and sawmills.
sealed partial class Dealings
{
    /// <summary>The doors of the land's own buildings, and which stand open. Null where nobody walks about, as in tests of the pages alone.</summary>
    public HouseWalls? Houses;
    /// <summary>Whether a player's door opens to them where they stand, locked or not; and what is done when a door has moved.</summary>
    public Func<Door, bool>? DoorOpens; public Action Swung = () => { };
    /// <summary>A household's door has been opened by hand, and who minds is the host's (HostIntruders.cs).</summary>
    public Action<int> Barged = _ => { };
    /// <summary>The hours in which a household that is at home keeps its door barred from within.</summary>
    public static bool BarredHours(int hour) => hour is >= 22 or < 5;
    internal const double InTheWay = 0.6;

    bool Opens(Door d) => DoorOpens?.Invoke(d) ?? _realm.OpensTo(d, Me);
    string DoorPrompt(Door d, bool mine) => (d.Broken ? mine ? "F  see to your broken door" : "F  look at the broken door" : d.Open ? "F  shut the door" : Opens(d) ? d.Locked ? "F  unlock and open the door" : "F  open the door" : "F  look at the door, which is locked") + (mine && !d.Broken ? "  ·  N  its lock and repairs" : "");
    /// <summary>Opens or shuts the player's door at hand. One that is broken, or locked against them, has its page opened.</summary>
    void SwingDoor()
    {
        if ((_realm.DoorOf(Me, At) ?? _realm.DoorAt(At)?.Door) is not { } d) return; if (d.Broken || !d.Open && !Opens(d)) { Open("door"); return; }
        if (d.Open && InDoorway(d.Middle)) { _word = "Somebody is standing in the doorway."; return; } _realm.Swing(d); Swung(); if (d.Locked) _word = d.Open ? "You unlock the door." : "The door shuts and locks.";
    }
    bool InDoorway(Point door) => Map.Distance(At, door) < InTheWay || Near.Any(n => Map.Distance(n.Deals.At, door) < InTheWay);

    /// <summary>The door of a home, an inn or the like that they stand at and face, from without or within.</summary>
    (int Key, Point At, int Household)? Doorway()
    {
        if (Houses?.DoorBy(At, Now, HandReach) is not { } d || !Faces(d.At)) return null; return (d.Key, d.At, d.Key >= 0 && d.Key < _realm.Houses.Count ? _realm.Houses[d.Key].Household : -1);
    }
    bool InsideOf(int key) => key >= 0 && Houses?.Inside(key, At, Now) == true;
    /// <summary>Whether a home is barred against them: by night, with somebody in, to all but their own kin and whoever has a bed there. From within it opens to anybody.</summary>
    bool Barred(int key, int household) => household >= 0 && Houses?.Open.Contains(key) == false && !InsideOf(key) && _realm.KinOf(Me)?.Id != household && Me.Bed != household && !LetIn(household) && (_frames.AtHome(_realm.Families[household], Part, Now) >= 0 ? BarredHours(Now.Hour) : key < _realm.Houses.Count && _realm.Houses[key].Locked);
    string DoorwayPrompt((int Key, Point At, int Household) d) => (Houses!.Open.Contains(d.Key) ? "F  shut the door" : Barred(d.Key, d.Household) ? (_frames.AtHome(_realm.Families[d.Household], Part, Now) >= 0 ? "F  try the door, which is barred for the night" : "F  try the door, which is locked") : "F  open the door") + (d.Household >= 0 && !InsideOf(d.Key) ? $"  ·  N  knock at the {_realm.NameOf(_realm.Families[d.Household])} family's door" : "");
    void SwingDoorway(int key)
    {
        if (Doorway() is not { } d || d.Key != key) return; if (Barred(key, d.Household)) { Open("barred:" + key); return; }
        if (!Houses!.Open.Remove(key)) Houses.Open.Add(key); else if (InDoorway(d.At)) { Houses.Open.Add(key); _word = "Somebody is standing in the doorway."; return; } Swung(); if (d.Household >= 0 && Houses.Open.Contains(key)) Barged(d.Household);
    }
    /// <summary>Knocks at the household's door they stand at, whoever else stands near.</summary>
    void Knock(double now)
    {
        if (_busy != Busy.None) return;
        if (_realm.DoorOf(Me, At) != null) { if (_page == "door") Open(""); else Open("door"); return; }
        if (Knocks != null)
        {
            int key = Doorway() is { Household: >= 0 } way ? way.Key : _realm.Houses.FindIndex(h => h is { Household: >= 0, Stage: House.Finished } && AtDoor(h)); if (key < 0) { _word = "There is no door here to knock at."; return; } if (InsideOf(key)) { _word = "You are inside."; return; }
            _knocksAt = (key, _realm.Houses[key].Household, Doorway() is { } door && door.Key == key ? door.At : _realm.Houses[key].Pitch.Door); Begin(Busy.Knock, now, KnockSeconds); return;
        }
        int at = Doorway() is { Household: >= 0 } d ? d.Household : _realm.Houses.Find(h => h is { Household: >= 0, Stage: House.Finished } && AtDoor(h))?.Household ?? -1;
        if (at < 0) _word = "There is no door here to knock at."; else Open("trade:" + at);
    }
    /// <summary>Two raps. What comes of it is the host's (HostKnocks.cs); null in tests of the pages alone, where the household's page is opened at once.</summary>
    const double KnockSeconds = 3; (int Key, int Household, Point At) _knocksAt; public Action<int, int, Point>? Knocks;
    /// <summary>Who has come to the door for them, or -1.</summary>
    public int Answering = -1;
    public void Unanswered(int household) => _word = "Nobody answers." + (_frames.OutOfDoors(_realm.Families[household], At, Part, Now) is { } o ? $" {_realm.Souls[o.Who].Name} is out, {Map.Distance(o.At, At):N0} m from here." : "");
    Sheet? BarredPage(int key)
    {
        if (Doorway() is not { Household: >= 0 } d || d.Key != key || !Barred(key, d.Household)) return null; string? no = _realm.WhyNotForce(Me);
        return new($"The {_realm.NameOf(_realm.Families[d.Household])} family's door", _frames.AtHome(_realm.Families[d.Household], Part, Now) >= 0 ? "It is barred from within for the night." : "It is locked. They are all out.", new Line[] { new("Somebody may answer a knock.", new Knob("knock", "Knock", true)),
            new($"To force it takes a quarter of the day, and the edge off a crowbar.{(no != null ? "\n" + Faint(no) : "")}\n{Faint("Forcing it is a crime, if anybody sees it.")}", new Knob($"forcedoor:{key}", "Force the door", no == null)) });
    }
    void ForceDoorway(int key)
    {
        if (Doorway() is not { Household: >= 0 } d || d.Key != key || !Barred(key, d.Household)) { _word = "That has changed."; return; }
        var saw = Saw(); if (_realm.ForceIn(Me, d.Household, At, saw) is not { } deed) { _word = "You cannot force it now."; return; } Houses!.Open.Add(key); Swung(); Barged(d.Household); Open(""); _word = $"It gives, and the door stands open. {deed.Say}";
    }
}
