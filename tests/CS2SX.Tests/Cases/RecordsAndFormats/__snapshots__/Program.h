#pragma once
#ifndef CS2SX_PROGRAM_H
#define CS2SX_PROGRAM_H

#include "_forward.h"
#include "_generics.h"

void CS2SX_Yield_Begin(int points);
void CS2SX_Yield_Return(int point);

typedef struct CS2SX_Iter_vtable
{
    int (*MoveNext)(void* self);
} CS2SX_Iter_vtable;

struct CS2SX_Iter
{
    int _rc;
    void (*_dtor)(void* self);   // __Destroy of the dynamic type
    void (*_gc)(void* self, CS2SX_GcVisit visit);   // _Gc of the dynamic type
    const CS2SX_ClassInfo* _class;   // run-time type (x is T)
    CS2SX_Iter_vtable* vtable;
    void* f_Current;
};

CS2SX_Iter* CS2SX_Iter_New(void);
void CS2SX_Iter_Ctor(CS2SX_Iter* self);
/* abstract: int CS2SX_Iter_MoveNext(CS2SX_Iter* self) */
void CS2SX_Iter_Reset(CS2SX_Iter* self);
void CS2SX_Iter_Dispose(CS2SX_Iter* self);

void CS2SX_Iter__Destroy(CS2SX_Iter* self);
extern const CS2SX_ClassInfo CS2SX_Iter_ClassInfo;
void CS2SX_Iter_Gc(void* self, CS2SX_GcVisit visit);
extern const CS2SX_GcKind CS2SX_Iter_GcKind;
void CS2SX_Iter_Free(CS2SX_Iter* self);
CS2SX_Iter* CS2SX_Iter_Retain(CS2SX_Iter* self);
typedef struct CS2SX_Iter_int_vtable
{
    int (*MoveNext)(void* self);
} CS2SX_Iter_int_vtable;

struct CS2SX_Iter_int
{
    int _rc;
    void (*_dtor)(void* self);   // __Destroy of the dynamic type
    void (*_gc)(void* self, CS2SX_GcVisit visit);   // _Gc of the dynamic type
    const CS2SX_ClassInfo* _class;   // run-time type (x is T)
    CS2SX_Iter_int_vtable* vtable;
    int f_Current;
};

CS2SX_Iter_int* CS2SX_Iter_int_New(void);
void CS2SX_Iter_int_Ctor(CS2SX_Iter_int* self);
/* abstract: int CS2SX_Iter_int_MoveNext(CS2SX_Iter_int* self) */
void CS2SX_Iter_int_Reset(CS2SX_Iter_int* self);
void CS2SX_Iter_int_Dispose(CS2SX_Iter_int* self);

void CS2SX_Iter_int__Destroy(CS2SX_Iter_int* self);
extern const CS2SX_ClassInfo CS2SX_Iter_int_ClassInfo;
void CS2SX_Iter_int_Gc(void* self, CS2SX_GcVisit visit);
extern const CS2SX_GcKind CS2SX_Iter_int_GcKind;
void CS2SX_Iter_int_Free(CS2SX_Iter_int* self);
CS2SX_Iter_int* CS2SX_Iter_int_Retain(CS2SX_Iter_int* self);
#ifndef CS2SX_LIST_Kind_DEFINED
#define CS2SX_LIST_Kind_DEFINED
CS2SX_LIST_DEFINE_HOOK_EQ(Kind, Kind, CS2SX_ID, CS2SX_NOREF, CS2SX_EQ_MEM)
#endif
typedef struct Pair_vtable
{
    const char* (*RecPrintMembers)(void* self);
    int (*RecKind)(void* self);
} Pair_vtable;

struct Pair
{
    int _rc;
    void (*_dtor)(void* self);   // __Destroy of the dynamic type
    void (*_gc)(void* self, CS2SX_GcVisit visit);   // _Gc of the dynamic type
    const CS2SX_ClassInfo* _class;   // run-time type (x is T)
    Pair_vtable* vtable;
    int f_X;
    int f_Y;
};

Pair* Pair_New(int X, int Y);
void Pair_Ctor(Pair* self, int X, int Y);
void Pair_Deconstruct(Pair* self, int* recDX, int* recDY);
const char* Pair_RecPrintMembers(Pair* self);
const char* Pair_ToString(Pair* self);
int Pair_RecKind(Pair* self);
int Pair_Equals(Pair* self, Pair* recO);
int Pair_op_eq(Pair* recA, Pair* recB);
int Pair_op_ne(Pair* recA, Pair* recB);

void Pair__Destroy(Pair* self);
extern const CS2SX_ClassInfo Pair_ClassInfo;
void Pair_Gc(void* self, CS2SX_GcVisit visit);
extern const CS2SX_GcKind Pair_GcKind;
void Pair_Free(Pair* self);
Pair* Pair_Retain(Pair* self);
typedef struct Hero_vtable
{
    const char* (*RecPrintMembers)(void* self);
    int (*RecKind)(void* self);
} Hero_vtable;

struct Hero
{
    int _rc;
    void (*_dtor)(void* self);   // __Destroy of the dynamic type
    void (*_gc)(void* self, CS2SX_GcVisit visit);   // _Gc of the dynamic type
    const CS2SX_ClassInfo* _class;   // run-time type (x is T)
    Hero_vtable* vtable;
    int f_Ready;
    const char* f_Name;
    int f_Level;
    Kind f_Element;
    Pair* f_Pos;
};

Hero* Hero_New(const char* Name, int Level, Kind Element, Pair* Pos);
void Hero_Ctor(Hero* self, const char* Name, int Level, Kind Element, Pair* Pos);
void Hero_Deconstruct(Hero* self, const char** recDName, int* recDLevel, Kind* recDElement, Pair** recDPos);
const char* Hero_RecPrintMembers(Hero* self);
const char* Hero_ToString(Hero* self);
int Hero_RecKind(Hero* self);
int Hero_Equals(Hero* self, Hero* recO);
int Hero_op_eq(Hero* recA, Hero* recB);
int Hero_op_ne(Hero* recA, Hero* recB);

void Hero__Destroy(Hero* self);
extern const CS2SX_ClassInfo Hero_ClassInfo;
void Hero_Gc(void* self, CS2SX_GcVisit visit);
extern const CS2SX_GcKind Hero_GcKind;
void Hero_Free(Hero* self);
Hero* Hero_Retain(Hero* self);
struct Deck
{
    int _rc;
    void (*_dtor)(void* self);   // __Destroy of the dynamic type
    void (*_gc)(void* self, CS2SX_GcVisit visit);   // _Gc of the dynamic type
    const CS2SX_ClassInfo* _class;   // run-time type (x is T)
    List_int* f_cards;
};

Deck* Deck_New(void);
void Deck_Ctor(Deck* self);
CS2SX_Iter_int* Deck_GetEnumerator(Deck* self);

void Deck__Destroy(Deck* self);
extern const CS2SX_ClassInfo Deck_ClassInfo;
void Deck_Gc(void* self, CS2SX_GcVisit visit);
extern const CS2SX_GcKind Deck_GcKind;
void Deck_Free(Deck* self);
Deck* Deck_Retain(Deck* self);
struct GetEnumerator_Iter
{
    CS2SX_Iter_int base;
    Deck* f_cs2sx_this;
    int f_cs2sx_state;
    int f_c;
    List_int* f_cs2sx_c1;
    int f_cs2sx_i1;
};

GetEnumerator_Iter* GetEnumerator_Iter_New(void);
void GetEnumerator_Iter_Ctor(GetEnumerator_Iter* self);
int GetEnumerator_Iter_MoveNext(GetEnumerator_Iter* self);

void GetEnumerator_Iter__Destroy(GetEnumerator_Iter* self);
extern const CS2SX_ClassInfo GetEnumerator_Iter_ClassInfo;
void GetEnumerator_Iter_Gc(void* self, CS2SX_GcVisit visit);
void GetEnumerator_Iter_Free(GetEnumerator_Iter* self);
GetEnumerator_Iter* GetEnumerator_Iter_Retain(GetEnumerator_Iter* self);
struct Node
{
    int _rc;
    void (*_dtor)(void* self);   // __Destroy of the dynamic type
    void (*_gc)(void* self, CS2SX_GcVisit visit);   // _Gc of the dynamic type
    const CS2SX_ClassInfo* _class;   // run-time type (x is T)
    int f_V;
};

Node* Node_New(int v);
void Node_Ctor(Node* self, int v);
int Node_Twice(Node* self);
const char* Node_Name(Node* self, const char* prefix);

void Node__Destroy(Node* self);
extern const CS2SX_ClassInfo Node_ClassInfo;
void Node_Gc(void* self, CS2SX_GcVisit visit);
extern const CS2SX_GcKind Node_GcKind;
void Node_Free(Node* self);
Node* Node_Retain(Node* self);
struct RecordsAndFormatsApp
{
    SwitchApp base;
};

void RecordsAndFormatsApp_Init(RecordsAndFormatsApp* self);
void RecordsAndFormatsApp_OnInit(RecordsAndFormatsApp* self);
void RecordsAndFormatsApp_OnFrame(RecordsAndFormatsApp* self);

void RecordsAndFormatsApp_Free(RecordsAndFormatsApp* self);


#endif
