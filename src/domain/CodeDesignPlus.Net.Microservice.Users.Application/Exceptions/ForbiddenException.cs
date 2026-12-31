namespace CodeDesignPlus.Net.Microservice.Users.Application.Exceptions;

/// <summary>
/// The caller is not allowed to do what it asked for. The REST API answers 403 instead of the 400 of any other rejection.
/// </summary>
/// <param name="error">The catalog error with the reason.</param>
public sealed class ForbiddenException(Error error) : CodeDesignPlusException(Layer.Application, error);
