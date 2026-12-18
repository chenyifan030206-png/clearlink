#include "policy.h"
#include <algorithm>
#include <new>
struct cl_session {
    uint64_t gen, last=0;
    enum { New, Pending, Active, Closed } state=New;
    unsigned caps=0, rate=1000, good=0, bad=0;
};
cl_session* cl_create(uint64_t g) {return g ? new(std::nothrow) cl_session{g}:nullptr;}
void cl_destroy(cl_session* s){delete s;}
void cl_revoke(cl_session* s){
    if(s){s->state=cl_session::Closed;s->caps=0;}
}
int cl_bind(cl_session* s,uint64_t g,int peer,int media){
    if(!s||s->gen!=g||s->state!=cl_session::New) return 0;
    if(peer!=1||media!=1){cl_revoke(s);return 0;}
    s->state=cl_session::Pending;
    return 1;
}
int cl_consent(cl_session* s,uint64_t g,unsigned scope,unsigned req,unsigned local,unsigned os){
    if(!s||s->gen!=g||s->state!=cl_session::Pending) return 0;
    unsigned allowed=scope==CL_SCREEN?31u:scope==CL_WINDOW?1u:0u;
    s->caps=req & local & os & allowed;
    if(!(s->caps&CL_VIEW)){cl_revoke(s);return 0;}
    s->state=cl_session::Active;
    return int(s->caps);
}
int cl_dispatch(cl_session* s,uint64_t g,unsigned cap,uint64_t seq){
    if(!s||s->gen!=g||s->state!=cl_session::Active||seq<=s->last||
       !cap||(cap&(cap-1))||!(cap&s->caps))return 0;
    s->last=seq;
    return 1;
}
int cl_turn_supported(int relay,int udp){return relay==1&&udp==1;}
/* One aggregate sample per 500 ms. The caller owns freshness checks. */
unsigned cl_rate_kbps(cl_session* s,int fresh,int loss,int excess,int queue){
    if(!s||s->state!=cl_session::Active)return 0;
    if(fresh!=1||loss<0||loss>1000||excess<0||queue<0){
        s->rate=std::min(1000u,s->rate);s->bad=s->good=0;
    }else if(queue>=80){
        s->rate=std::max(300u,s->rate*6/10);s->bad=s->good=0;
    }else if(loss>30||excess>25||queue>30){
        s->good=0;
        if(++s->bad>=2){s->rate=std::max(300u,s->rate*8/10);s->bad=0;}
    }else{
        s->bad=0;
        if(loss<10&&excess<10&&queue<10){
            if(++s->good>=10){s->rate=std::min(15000u,s->rate*108/100);s->good=0;}
        }else s->good=0;
    }
    return s->rate;
}
