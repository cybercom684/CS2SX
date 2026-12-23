#pragma once
#ifndef CS2SX_PROGRAM_H
#define CS2SX_PROGRAM_H

#include "_forward.h"
#include "_generics.h"

#ifndef CS2SX_LIST_Shape_DEFINED
#define CS2SX_LIST_Shape_DEFINED
CS2SX_LIST_DEFINE_HOOK_EQ(Shape, Shape, CS2SX_ID, CS2SX_NOREF, CS2SX_EQ_MEM)
#endif
#ifndef CS2SX_LIST_Access_DEFINED
#define CS2SX_LIST_Access_DEFINED
CS2SX_LIST_DEFINE_HOOK_EQ(Access, Access, CS2SX_ID, CS2SX_NOREF, CS2SX_EQ_MEM)
#endif
typedef struct Animal_vtable
{
    const char* (*Sound)(void* self);
    const char* (*RecPrintMembers)(void* self);
    int (*RecKind)(void* self);
} Animal_vtable;

struct Animal
{
    int _rc;
    void (*_dtor)(void* self);   // __Destroy of the dynamic type
    void (*_gc)(void* self, CS2SX_GcVisit visit);   // _Gc of the dynamic type
    const CS2SX_ClassInfo* _class;   // run-time type (x is T)
    Animal_vtable* vtable;
    const char* f_Name;
};

Animal* Animal_New(const char* Name);
void Animal_Ctor(Animal* self, const char* Name);
/* abstract: const char* Animal_Sound(Animal* self) */
void Animal_Deconstruct(Animal* self, const char** recDName);
const char* Animal_RecPrintMembers(Animal* self);
const char* Animal_ToString(Animal* self);
int Animal_RecKind(Animal* self);
int Animal_Equals(Animal* self, Animal* recO);
int Animal_op_eq(Animal* recA, Animal* recB);
int Animal_op_ne(Animal* recA, Animal* recB);

void Animal__Destroy(Animal* self);
extern const CS2SX_ClassInfo Animal_ClassInfo;
void Animal_Gc(void* self, CS2SX_GcVisit visit);
extern const CS2SX_GcKind Animal_GcKind;
void Animal_Free(Animal* self);
Animal* Animal_Retain(Animal* self);
struct Dog
{
    Animal base;
    int f_Age;
};

Dog* Dog_New(const char* Name, int Age);
void Dog_Ctor(Dog* self, const char* Name, int Age);
const char* Dog_Sound(Dog* self);
void Dog_Deconstruct(Dog* self, const char** recDName, int* recDAge);
const char* Dog_RecPrintMembers(Dog* self);
const char* Dog_ToString(Dog* self);
int Dog_RecKind(Dog* self);
int Dog_Equals(Dog* self, Dog* recO);
int Dog_op_eq(Dog* recA, Dog* recB);
int Dog_op_ne(Dog* recA, Dog* recB);

void Dog__Destroy(Dog* self);
extern const CS2SX_ClassInfo Dog_ClassInfo;
void Dog_Gc(void* self, CS2SX_GcVisit visit);
void Dog_Free(Dog* self);
Dog* Dog_Retain(Dog* self);
struct GameOverException
{
    Exception base;
    int f_Score;
};

extern const CS2SX_TypeInfo CS2SX_TI_GameOverException;
GameOverException* GameOverException_New(int score);
void GameOverException_Ctor(GameOverException* self, int score);

void GameOverException_Free(GameOverException* self);
struct Counter
{
    int _rc;
    void (*_dtor)(void* self);   // __Destroy of the dynamic type
    void (*_gc)(void* self, CS2SX_GcVisit visit);   // _Gc of the dynamic type
    const CS2SX_ClassInfo* _class;   // run-time type (x is T)
    Action_int_t f_Changed;
    int f_v;
};

Counter* Counter_New(void);
void Counter_Ctor(Counter* self);
void Counter_Inc(Counter* self);
Counter* Counter_op_add(Counter* c, int n);

void Counter__Destroy(Counter* self);
extern const CS2SX_ClassInfo Counter_ClassInfo;
void Counter_Gc(void* self, CS2SX_GcVisit visit);
extern const CS2SX_GcKind Counter_GcKind;
void Counter_Free(Counter* self);
Counter* Counter_Retain(Counter* self);
int Counter_get_Value(Counter* self);
void Counter_set_Value(Counter* self, int value);
// C# value-type struct: Money
typedef struct Money {
    long long Cents;
} Money;
#ifndef CS2SX_Nullable_Money_DEFINED
#define CS2SX_Nullable_Money_DEFINED
typedef struct Nullable_Money { Money value; int has; } Nullable_Money;
#endif
Money Money_New(long long c);
int Money_CompareTo(Money* self, Money o);
const char* Money_ToString(Money* self);
Money Money_op_add(Money a, Money b);
int Money_op_gt(Money a, Money b);
int Money_op_lt(Money a, Money b);
int Money_Equals(Money a, Money b);
#ifndef CS2SX_LIST_Money_DEFINED
#define CS2SX_LIST_Money_DEFINED
CS2SX_LIST_DEFINE_HOOK_EQ(Money, Money, CS2SX_ID, CS2SX_NOREF, Money_Equals)
#endif

const char* Ext_Twice(const char* s);
int Ext_SumAll(List_int* xs);

struct Res
{
    int _rc;
    void (*_dtor)(void* self);   // __Destroy of the dynamic type
    void (*_gc)(void* self, CS2SX_GcVisit visit);   // _Gc of the dynamic type
    const CS2SX_ClassInfo* _class;   // run-time type (x is T)
};

extern int Res_Open;
Res* Res_New(void);
void Res_Ctor(Res* self);
void Res_Dispose(Res* self);

void Res__Destroy(Res* self);
extern const CS2SX_ClassInfo Res_ClassInfo;
void Res_Gc(void* self, CS2SX_GcVisit visit);
extern const CS2SX_GcKind Res_GcKind;
void Res_Free(Res* self);
Res* Res_Retain(Res* self);
struct ProbeApp
{
    SwitchApp base;
};

void ProbeApp_Init(ProbeApp* self);
const char* ProbeApp_Describe(void* o);
_Tuple2_int_int ProbeApp_MinMax(int* a);
int ProbeApp_Fib(int n);
void ProbeApp_OnInit(ProbeApp* self);
int ProbeApp_Fib__Go(int k);

void ProbeApp_Free(ProbeApp* self);
struct __Ref_int
{
    int _rc;
    void (*_dtor)(void* self);   // __Destroy of the dynamic type
    void (*_gc)(void* self, CS2SX_GcVisit visit);   // _Gc of the dynamic type
    const CS2SX_ClassInfo* _class;   // run-time type (x is T)
    int f_V;
};

__Ref_int* __Ref_int_New(int v);
void __Ref_int_Ctor(__Ref_int* self, int v);

void __Ref_int__Destroy(__Ref_int* self);
extern const CS2SX_ClassInfo __Ref_int_ClassInfo;
void __Ref_int_Gc(void* self, CS2SX_GcVisit visit);
extern const CS2SX_GcKind __Ref_int_GcKind;
void __Ref_int_Free(__Ref_int* self);
__Ref_int* __Ref_int_Retain(__Ref_int* self);


#endif
