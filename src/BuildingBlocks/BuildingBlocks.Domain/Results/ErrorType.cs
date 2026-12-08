namespace BuildingBlocks.Domain.Results;

/// <summary>Category of an expected failure. Drives the HTTP status code at the API edge.</summary>
public enum ErrorType
{
    /// <summary>
    /// A domain rule was broken (HTTP 422). Not a catch-all: infrastructure failures (database,
    /// network, provider outages) are exceptions, not errors (docs/standards/coding.md, rule 6).
    /// </summary>
    Failure = 0,

    /// <summary>Input is malformed or invalid (HTTP 400).</summary>
    Validation = 1,

    /// <summary>The resource does not exist or is not visible to the caller (HTTP 404).</summary>
    NotFound = 2,

    /// <summary>The request conflicts with current state, e.g. a duplicate (HTTP 409).</summary>
    Conflict = 3,

    /// <summary>The caller is authenticated but not allowed (HTTP 403).</summary>
    Forbidden = 4,

    /// <summary>The caller is not authenticated (HTTP 401).</summary>
    Unauthorized = 5,
}
