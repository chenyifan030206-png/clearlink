#pragma once
#include <openssl/evp.h>
#include <openssl/rand.h>
#include <array>
#include <memory>
#include <string>
#include <stdexcept>
#include <chrono>

namespace lab {
using Key = std::unique_ptr<EVP_PKEY,decltype(&EVP_PKEY_free)>;
using Context = std::unique_ptr<EVP_MD_CTX,decltype(&EVP_MD_CTX_free)>;
using Signature = std::array<unsigned char,64>;

inline void check(bool ok) {
    if (!ok) throw std::runtime_error("signaling binding failed");
}
inline Key generate() {
    Key k(EVP_PKEY_Q_keygen(nullptr,nullptr,"ED25519"), EVP_PKEY_free);
    check(bool(k));
    return k;
}
inline std::string identity(EVP_PKEY* k) {
    std::string id(32,0);
    size_t size=id.size();
    check(EVP_PKEY_get_raw_public_key(k,reinterpret_cast<unsigned char*>(id.data()),&size)==1 && size==32);
    return id;
}
inline Signature sign(EVP_PKEY* k,const std::string& message) {
    Context ctx(EVP_MD_CTX_new(),EVP_MD_CTX_free);
    Signature sig{};
    size_t size=sig.size();
    check(ctx && EVP_DigestSignInit(ctx.get(),nullptr,nullptr,nullptr,k)==1);
    check(EVP_DigestSign(ctx.get(),sig.data(),&size,
        reinterpret_cast<const unsigned char*>(message.data()),message.size())==1 && size==sig.size());
    return sig;
}
// Local fixture pins exactly one sender per role. Fixed-width public keys and
// challenge precede the only variable-length field (the unmodified SDP).
class Receiver {
    using Clock=std::chrono::steady_clock;
    Key trusted{nullptr,EVP_PKEY_free};
    std::string prefix;
    Clock::time_point expiry;
    bool used=false;
public:
    Receiver(const std::string& sender,const std::string& recipient,
             const std::string& challenge,char role,Clock::time_point until)
        : expiry(until) {
        check(sender.size()==32 && recipient.size()==32 && sender!=recipient &&
              challenge.size()==32 && (role=='H' || role=='C'));
        trusted.reset(EVP_PKEY_new_raw_public_key(EVP_PKEY_ED25519,nullptr,
            reinterpret_cast<const unsigned char*>(sender.data()),sender.size()));
        check(bool(trusted));
        prefix=std::string("ClearLink/LAB/1/STRICT/SDP/")+role+sender+recipient+challenge;
    }
    bool accept(const std::string& sdp,const Signature& sig) {
        if (used || Clock::now()>=expiry || sdp.empty() || sdp.size()>65536) return false;
        Context ctx(EVP_MD_CTX_new(),EVP_MD_CTX_free);
        check(ctx && EVP_DigestVerifyInit(ctx.get(),nullptr,nullptr,nullptr,trusted.get())==1);
        auto bytes=prefix+sdp;
        used=EVP_DigestVerify(ctx.get(),sig.data(),sig.size(),
            reinterpret_cast<const unsigned char*>(bytes.data()),bytes.size())==1;
        return used;
    }
};
inline std::string challenge() {
    std::string value(32,0);
    check(RAND_bytes(reinterpret_cast<unsigned char*>(value.data()),32)==1);
    return value;
}
inline void bind(EVP_PKEY* sender,EVP_PKEY* recipient,const std::string& nonce,
                 char role,const std::string& sdp) {
    auto a=identity(sender), b=identity(recipient);
    auto deadline=std::chrono::steady_clock::now()+std::chrono::seconds(5);
    Receiver receiver(a,b,nonce,role,deadline);
    auto message=std::string("ClearLink/LAB/1/STRICT/SDP/")+role+a+b+nonce+sdp;
    auto sig=sign(sender,message);
    check(!receiver.accept(sdp+"x",sig));
    check(!receiver.accept(sdp,sign(recipient,message)));
    check(!Receiver(a,b,nonce,role=='H'?'C':'H',deadline).accept(sdp,sig));
    check(!Receiver(a,b,challenge(),role,deadline).accept(sdp,sig));
    check(!Receiver(a,b,nonce,role,std::chrono::steady_clock::now()).accept(sdp,sig));
    check(receiver.accept(sdp,sig));
    check(!receiver.accept(sdp,sig));
}
} // namespace lab
