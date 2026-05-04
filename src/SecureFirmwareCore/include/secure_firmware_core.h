/**
 * @file secure_firmware_core.h
 * @brief C ABI for portfolio security checks (HMAC telemetry/commands, replay, secure boot).
 *
 * Matches the canonical formats used by AeroTestBench.Core (AUTHv1 / CMDv1 / manifest RSA).
 * Intended for embedded-style integration tests (Python ctypes, C# P/Invoke) and future native linkage.
 */
#ifndef SECURE_FIRMWARE_CORE_H
#define SECURE_FIRMWARE_CORE_H

#include <stddef.h>
#include <stdint.h>

#if defined(_WIN32) && defined(SFC_BUILD_SHARED)
#define SFC_API __declspec(dllexport)
#elif defined(_WIN32) && defined(SFC_USE_SHARED)
#define SFC_API __declspec(dllimport)
#else
#define SFC_API
#endif

#ifdef __cplusplus
extern "C" {
#endif

/** Result codes (stable ABI). */
typedef enum SfcResult {
    SFC_OK = 0,
    SFC_ERR_PARSE = 1,
    SFC_ERR_SCHEMA = 2,
    SFC_ERR_HMAC = 3,
    SFC_ERR_REPLAY = 4,
    SFC_ERR_TIMESTAMP = 5,
    SFC_ERR_SEQUENCE_MISMATCH = 6,
    SFC_ERR_COMMAND_ALLOWLIST = 7,
    SFC_ERR_BOOT_SCHEMA = 10,
    SFC_ERR_BOOT_DIGEST = 11,
    SFC_ERR_BOOT_SIGNATURE = 12,
    SFC_ERR_BOOT_PARSE = 13,
    SFC_ERR_INTERNAL = 99
} SfcResult;

/** Opaque per-process replay state (telemetry per deviceId + optional monotonic command sequence). */
typedef struct SfcReplayStore SfcReplayStore;

SFC_API SfcReplayStore* sfc_replay_create(void);
SFC_API void sfc_replay_destroy(SfcReplayStore* store);
SFC_API void sfc_replay_reset(SfcReplayStore* store);

/**
 * Verifies signed UDP telemetry JSON (schema aerobench.auth.v1): HMAC-SHA256, timestamp skew,
 * inner payload sequence vs envelope, optional replay guard keyed by inner deviceId.
 *
 * @param clock_unix_ms verifier clock in milliseconds since Unix epoch (pass from host test harness).
 * @param max_skew_ms allowed |timestamp - clock| (same default spirit as C#: 120000).
 */
SFC_API SfcResult sfc_verify_telemetry_datagram(
    const char* datagram_json_utf8,
    const uint8_t* hmac_key,
    size_t hmac_key_len,
    int64_t clock_unix_ms,
    int64_t max_skew_ms,
    SfcReplayStore* replay_store,
    char* error_buf,
    size_t error_buf_len);

/**
 * Verifies signed TCP command JSON (schema aerobench.cmd.v1): allowlist, HMAC, timestamp skew,
 * optional strictly increasing sequence when replay_store is non-NULL.
 */
SFC_API SfcResult sfc_verify_command_line(
    const char* command_json_utf8,
    const uint8_t* hmac_key,
    size_t hmac_key_len,
    int64_t clock_unix_ms,
    int64_t max_skew_ms,
    SfcReplayStore* replay_store,
    char* error_buf,
    size_t error_buf_len);

/**
 * Verifies secure-boot bundle in memory: manifest JSON + firmware bytes + RSA public key PEM.
 * Schema aerobench.secureboot.edu.v1; RSA-PKCS1-SHA256 over UTF-8
 * version|firmware_file|sha256_hash|build_timestamp.
 */
SFC_API SfcResult sfc_verify_secure_boot(
    const char* manifest_json_utf8,
    const uint8_t* firmware,
    size_t firmware_len,
    const char* rsa_pubkey_pem_utf8,
    char* error_buf,
    size_t error_buf_len);

#ifdef __cplusplus
}
#endif

#endif
