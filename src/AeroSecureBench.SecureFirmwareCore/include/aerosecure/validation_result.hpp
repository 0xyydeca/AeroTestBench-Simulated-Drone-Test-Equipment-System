#pragma once

#include <string>

namespace aerosecure {

/** High-level outcome of a simulated security check (no real hardware). */
enum class ValidationResultCode {
    Ok = 0,
    ParseError,
    SchemaError,
    HmacMismatch,
    ReplayRejected,
    TimestampOutOfRange,
    SequenceMismatch,
    CommandNotAllowed,
    BootDigestMismatch,
    BootSignatureInvalid,
    BootManifestError,
    /** `firmware_file` (or manifest) missing on disk during `verify_bundle`. */
    BootFirmwareMissing,
    InternalError
};

/** Small value object: code + human-readable detail for logs or tests. */
struct ValidationResult {
    ValidationResultCode code{ValidationResultCode::Ok};
    std::string detail;

    static ValidationResult ok() { return {ValidationResultCode::Ok, {}}; }

    static ValidationResult fail(ValidationResultCode c, std::string msg)
    {
        return {c, std::move(msg)};
    }

    [[nodiscard]] bool is_ok() const { return code == ValidationResultCode::Ok; }
};

} // namespace aerosecure
