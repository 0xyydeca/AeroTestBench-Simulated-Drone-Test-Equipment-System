#pragma once

#include <string>

namespace aerosecure {

/** High-level outcome for educational telemetry gate checks (not a formal certification enum). */
enum class TelemetryVerdictKind {
    Accept,
    Reject
};

/**
 * ACCEPT / REJECT plus a short **reason** string for logging or teaching.
 * When `kind == Accept`, `reason` is typically empty.
 */
struct TelemetryVerdict {
    TelemetryVerdictKind kind{TelemetryVerdictKind::Reject};
    std::string reason;

    [[nodiscard]] bool is_accept() const { return kind == TelemetryVerdictKind::Accept; }

    static TelemetryVerdict accept() { return {TelemetryVerdictKind::Accept, {}}; }

    static TelemetryVerdict reject(std::string r) { return {TelemetryVerdictKind::Reject, std::move(r)}; }
};

} // namespace aerosecure
