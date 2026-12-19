// In-process WebRTC interoperability lab only. Never accepts user-provided SDP.
#include <rtc/rtc.hpp>
#include <chrono>
#include "binding.hpp"
#include <thread>
#include <iostream>
#include <future>
using namespace std::chrono_literals;
template<class Predicate> void wait_until_ready(Predicate predicate){
    auto deadline=std::chrono::steady_clock::now()+5s;
    while(!predicate()){
        if(std::chrono::steady_clock::now()>=deadline)throw std::runtime_error("RTC timeout");
        std::this_thread::sleep_for(10ms);
    }
}
int main() try {
    using Peer=rtc::PeerConnection;
    rtc::Configuration config;
    config.disableAutoNegotiation=true;
    config.disableFingerprintVerification=false;
    config.iceServers.clear();
    Peer a(config),b(config);
    auto incoming=std::make_shared<std::promise<std::shared_ptr<rtc::DataChannel>>>();
    auto future=incoming->get_future();
    b.onDataChannel([incoming](auto channel){incoming->set_value(channel);});
    auto tx=a.createDataChannel("probe");
    auto controller=lab::generate(),host=lab::generate();
    const auto nonce=lab::challenge();
    auto exchange=[&](Peer& from, Peer& to, rtc::Description::Type type){
        from.setLocalDescription(type);
        wait_until_ready([&]{return from.gatheringState()==Peer::GatheringState::Complete;});
        auto description=from.localDescription().value();
        auto candidates=description.candidates();
        lab::check(description.fingerprint().has_value() && !candidates.empty() && candidates.size()<=16);
        for (auto& c:candidates) {
            lab::check(c.type()==rtc::Candidate::Type::Host &&
                c.transportType()==rtc::Candidate::TransportType::Udp);
        }
        bool offer=type==rtc::Description::Type::Offer;
        lab::bind(offer?controller.get():host.get(),offer?host.get():controller.get(),
                  nonce,offer?'C':'H',std::string(description));
        to.setRemoteDescription(description);
    };
    exchange(a,b,rtc::Description::Type::Offer);
    exchange(b,a,rtc::Description::Type::Answer);
    if(future.wait_for(5s)!=std::future_status::ready)return 2;
    auto rx=future.get();
    wait_until_ready([&]{return tx->isOpen()&&rx->isOpen();});
    tx->send(std::string("clearlink-probe"));
    wait_until_ready([&]{return rx->availableAmount()>0;});
    auto packet=rx->receive();
    if(!packet||std::get<std::string>(*packet)!="clearlink-probe")throw std::runtime_error("payload mismatch");
    rtc::Candidate local,remote;
    if(!a.getSelectedCandidatePair(&local,&remote))throw std::runtime_error("no selected pair");
    std::cout<<"selected local="<<int(local.type())<<" remote="<<int(remote.type())
             <<" family="<<int(remote.family())<<" overlay=unknown\n";
    bool hosts=local.type()==rtc::Candidate::Type::Host&&remote.type()==rtc::Candidate::Type::Host;
    if(!hosts) std::cout<<"PARTIAL: host/host not observed\n";
    else
    std::cout<<"PASS same-process host/host data channel only\n";
    a.close();b.close();
} catch(const std::exception& e){std::cerr<<e.what()<<'\n';return 1;}
