namespace ACBookSync.Core.Enums;

/// <summary>
/// Tipo di operazione registrata nel changelog per un nodo.
/// </summary>
public enum ChangeOperation
{
    Create,
    Update,
    Move,
    Delete
}
