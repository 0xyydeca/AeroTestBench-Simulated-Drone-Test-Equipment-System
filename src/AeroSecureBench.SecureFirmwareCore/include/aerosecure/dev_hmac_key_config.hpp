#pragma once

#include <string>
#include <vector>

namespace aerosecure {

/**
 * Load a **development-only** shared HMAC key from the environment.
 *
 * Reads **`AEROTESTBENCH_DEV_HMAC_KEY_HEX`**: an even-length **hex** string (UTF-8), minimum **32 hex
 * characters** (16 bytes) after stripping whitespace. No production secrets belong in source; use a
 * local env var or a gitignored file (see `load_dev_hmac_key_from_hex_file_line`).
 */
[[nodiscard]] bool load_dev_hmac_key_from_environment(std::vector<uint8_t>& out, std::string* err = nullptr);

/**
 * Reads a text file, skips empty lines and lines whose first non-space character is `#`, and decodes
 * the first remaining line as hex (same rules as the environment variable). Intended for a path such as
 * `config/dev-hmac-key.hex` that you keep **out of git** (see `.gitignore` and `config/dev-hmac-key.hex.example`).
 */
[[nodiscard]] bool load_dev_hmac_key_from_hex_file_line(const std::string& path, std::vector<uint8_t>& out, std::string* err = nullptr);

} // namespace aerosecure
