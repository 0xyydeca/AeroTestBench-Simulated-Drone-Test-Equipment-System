#include <aerosecure/crypto_service.hpp>

#include <aerosecure/secure_command_packet.hpp>
#include <aerosecure/secure_telemetry_packet.hpp>

#include <utility>

#include <openssl/bio.h>
#include <openssl/crypto.h>
#include <openssl/evp.h>
#include <openssl/hmac.h>
#include <openssl/pem.h>
#include <openssl/sha.h>

namespace aerosecure {

CryptoService::CryptoService(std::vector<uint8_t> dev_hmac_key)
    : dev_hmac_key_(std::move(dev_hmac_key))
{
}

void CryptoService::set_dev_hmac_key(std::vector<uint8_t> key)
{
    dev_hmac_key_ = std::move(key);
}

bool CryptoService::GenerateTelemetryAuthTag(SecureTelemetryPacket& packet) const
{
    if (!has_dev_hmac_key())
        return false;
    packet.compute_auth_tag(*this, dev_hmac_key_);
    return !packet.auth_tag.empty();
}

bool CryptoService::ValidateTelemetryAuthTag(const SecureTelemetryPacket& packet) const
{
    if (!has_dev_hmac_key())
        return false;
    return packet.verify_auth_tag(*this, dev_hmac_key_);
}

bool CryptoService::GenerateCommandAuthTag(SecureCommandPacket& command) const
{
    if (!has_dev_hmac_key())
        return false;
    command.compute_auth_tag(*this, dev_hmac_key_);
    return !command.auth_tag.empty();
}

bool CryptoService::ValidateCommandAuthTag(const SecureCommandPacket& command) const
{
    if (!has_dev_hmac_key())
        return false;
    return command.verify_auth_tag(*this, dev_hmac_key_);
}

bool CryptoService::hmac_sha256(
    const uint8_t* key,
    const size_t key_len,
    const uint8_t* data,
    const size_t data_len,
    unsigned char out_mac[32]) const
{
    unsigned int mac_len = 0;
    const unsigned char* p = HMAC(
        EVP_sha256(),
        key,
        static_cast<int>(key_len),
        data,
        data_len,
        out_mac,
        &mac_len);
    return p != nullptr && mac_len == 32;
}

bool CryptoService::mac_equal_32(const unsigned char* a, const unsigned char* b) const
{
    return CRYPTO_memcmp(a, b, 32) == 0;
}

bool CryptoService::sha256(const uint8_t* data, const size_t len, unsigned char out_digest[32]) const
{
    SHA256(data, len, out_digest);
    return true;
}

bool CryptoService::base64_encode(const unsigned char* data, const size_t len, std::string& out_b64) const
{
    out_b64.clear();
    if (!data || len == 0)
        return false;

    BIO* const mem = BIO_new(BIO_s_mem());
    BIO* const b64 = BIO_new(BIO_f_base64());
    if (!mem || !b64)
    {
        BIO_free_all(mem);
        BIO_free_all(b64);
        return false;
    }
    BIO_set_flags(b64, BIO_FLAGS_BASE64_NO_NL);
    BIO* const bio = BIO_push(b64, mem);
    if (BIO_write(bio, data, static_cast<int>(len)) != static_cast<int>(len))
    {
        BIO_free_all(bio);
        return false;
    }
    if (BIO_flush(bio) != 1)
    {
        BIO_free_all(bio);
        return false;
    }

    BUF_MEM* ptr = nullptr;
    BIO_get_mem_ptr(mem, &ptr);
    if (!ptr || !ptr->data)
    {
        BIO_free_all(bio);
        return false;
    }
    out_b64.assign(ptr->data, ptr->length);
    BIO_free_all(bio);
    return true;
}

bool CryptoService::base64_decode(const std::string& in, std::vector<unsigned char>& out) const
{
    out.clear();
    if (in.empty())
        return false;

    BIO* b64 = BIO_new(BIO_f_base64());
    BIO_set_flags(b64, BIO_FLAGS_BASE64_NO_NL);
    BIO* mem = BIO_new_mem_buf(in.data(), static_cast<int>(in.size()));
    if (!b64 || !mem)
    {
        BIO_free_all(mem);
        BIO_free(b64);
        return false;
    }
    mem = BIO_push(b64, mem);
    out.resize(in.size());
    const int n = BIO_read(mem, out.data(), static_cast<int>(out.size()));
    BIO_free_all(mem);
    if (n <= 0)
    {
        out.clear();
        return false;
    }
    out.resize(static_cast<size_t>(n));
    return true;
}

bool CryptoService::rsa_pkcs1_sha256_verify(
    const uint8_t* message,
    const size_t message_len,
    const std::vector<unsigned char>& signature,
    const std::string& rsa_public_key_pem) const
{
    BIO* bio = BIO_new_mem_buf(rsa_public_key_pem.data(), static_cast<int>(rsa_public_key_pem.size()));
    if (!bio)
        return false;

    EVP_PKEY* pkey = PEM_read_bio_PUBKEY(bio, nullptr, nullptr, nullptr);
    BIO_free(bio);
    if (!pkey)
        return false;

    EVP_MD_CTX* ctx = EVP_MD_CTX_new();
    if (!ctx)
    {
        EVP_PKEY_free(pkey);
        return false;
    }

    const int ok = EVP_DigestVerifyInit(ctx, nullptr, EVP_sha256(), nullptr, pkey)
        && EVP_DigestVerifyUpdate(ctx, message, message_len)
        && EVP_DigestVerifyFinal(ctx, signature.data(), signature.size());

    EVP_MD_CTX_free(ctx);
    EVP_PKEY_free(pkey);
    return ok == 1;
}

bool CryptoService::hex_to_digest32(const std::string& hex, std::vector<unsigned char>& out32) const
{
    long lenl = 0;
    unsigned char* buf = OPENSSL_hexstr2buf(hex.c_str(), &lenl);
    if (!buf || lenl != 32)
    {
        OPENSSL_free(buf);
        return false;
    }
    out32.assign(buf, buf + static_cast<size_t>(lenl));
    OPENSSL_free(buf);
    return true;
}

} // namespace aerosecure
