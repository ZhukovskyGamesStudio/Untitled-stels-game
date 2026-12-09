namespace Stealth.Level
{
    /// <summary>
    /// How an office of blocks is laid out: each kind of office house a plan of its own (<see cref="HouseKinds.Apply"/>;
    /// the schemes themselves — PlanGenerator.Blocks). Racetrack: the office. Court: the business centre. Grid: the data
    /// centre. Sheds: the warehouse. Axis: the headquarters. Append only (the value is in the level settings).
    /// </summary>
    public enum OfficeLayout : byte { Racetrack, Court, Grid, Sheds, Axis }
}
