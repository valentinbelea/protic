using System;
using System.Collections.Generic;

namespace DocumentPortal.Services
{
    /// <summary>A localization key with the arguments of its placeholders (an argument may itself be a ServiceMessage).</summary>
    public sealed record ServiceMessage(string Key, params object[] Args);

    public enum ServiceErrorKind
    {
        Validation,
        NotFound,
        Forbidden,
        Conflict
    }

    /// <summary>
    /// Outcome of a business operation. MessageKey is a localization key (SharedResource);
    /// Field, when set, names the input field the error belongs to.
    /// </summary>
    public class ServiceResult
    {
        public bool Succeeded { get; protected init; }
        public ServiceErrorKind? ErrorKind { get; protected init; }
        public string? MessageKey { get; protected init; }
        public string? Field { get; protected init; }
        /// <summary>Arguments of the placeholders of <see cref="MessageKey"/> (formatted after localization).</summary>
        public object[] Args { get; protected init; } = Array.Empty<object>();
        /// <summary>Further messages (e.g. every conflict of a regeneration).</summary>
        public IReadOnlyList<ServiceMessage> Details { get; protected init; } = Array.Empty<ServiceMessage>();

        public static ServiceResult Ok() => new() { Succeeded = true };
        public static ServiceResult Fail(ServiceErrorKind kind, string messageKey, string? field = null) =>
            new() { ErrorKind = kind, MessageKey = messageKey, Field = field };
        public static ServiceResult Fail(ServiceErrorKind kind, ServiceMessage message, string? field = null,
            IReadOnlyList<ServiceMessage>? details = null) =>
            new() { ErrorKind = kind, MessageKey = message.Key, Args = message.Args, Field = field, Details = details ?? Array.Empty<ServiceMessage>() };

        public static ServiceResult NotFound() => Fail(ServiceErrorKind.NotFound, "The requested item was not found.");
        public static ServiceResult Forbidden() => Fail(ServiceErrorKind.Forbidden, "You are not allowed to perform this operation.");
    }

    public class ServiceResult<T> : ServiceResult
    {
        public T? Value { get; private init; }

        public static ServiceResult<T> Ok(T value) => new() { Succeeded = true, Value = value };
        public static new ServiceResult<T> Fail(ServiceErrorKind kind, string messageKey, string? field = null) =>
            new() { ErrorKind = kind, MessageKey = messageKey, Field = field };
        public static new ServiceResult<T> Fail(ServiceErrorKind kind, ServiceMessage message, string? field = null,
            IReadOnlyList<ServiceMessage>? details = null) => From(ServiceResult.Fail(kind, message, field, details));
        public static ServiceResult<T> From(ServiceResult failure) =>
            new() { ErrorKind = failure.ErrorKind, MessageKey = failure.MessageKey, Field = failure.Field, Args = failure.Args, Details = failure.Details };
        public static new ServiceResult<T> NotFound() => From(ServiceResult.NotFound());
        public static new ServiceResult<T> Forbidden() => From(ServiceResult.Forbidden());
    }
}
