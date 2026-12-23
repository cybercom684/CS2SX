#pragma once
#ifndef CS2SX_PROGRAM_H
#define CS2SX_PROGRAM_H

#include "_forward.h"
#include "_generics.h"

struct Player
{
    int _rc;
    void (*_dtor)(void* self);   // __Destroy of the dynamic type
    void (*_gc)(void* self, CS2SX_GcVisit visit);   // _Gc of the dynamic type
    const CS2SX_ClassInfo* _class;   // run-time type (x is T)
    const char* f_Name;
    int f_Score;
};

Player* Player_New(const char* n, int s);
void Player_Ctor(Player* self, const char* n, int s);

void Player__Destroy(Player* self);
extern const CS2SX_ClassInfo Player_ClassInfo;
void Player_Gc(void* self, CS2SX_GcVisit visit);
extern const CS2SX_GcKind Player_GcKind;
void Player_Free(Player* self);
Player* Player_Retain(Player* self);
struct ProbeApp
{
    SwitchApp base;
};

void ProbeApp_Init(ProbeApp* self);
void ProbeApp_OnInit(ProbeApp* self);

void ProbeApp_Free(ProbeApp* self);


#endif
