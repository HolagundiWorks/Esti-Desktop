namespace Esti.Infrastructure;

/// <summary>
/// What a person may do, each level including those before it. A viewer only reads; an estimator prepares and edits
/// projects; a manager also approves, keeps the company records and exchanges documents; an administrator manages people.
/// </summary>
public enum UserRole { Viewer, Estimator, Manager, Administrator }
