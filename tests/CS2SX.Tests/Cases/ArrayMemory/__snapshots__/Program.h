#pragma once
#ifndef CS2SX_PROGRAM_H
#define CS2SX_PROGRAM_H

#include "_forward.h"
#include "_interfaces.h"

struct Item
{
    int _rc;
    void (*_dtor)(void* self);   // __Destroy of the dynamic type
    void (*_gc)(void* self, CS2SX_GcVisit visit);   // _Gc of the dynamic type
    const CS2SX_ClassInfo* _class;   // run-time type (x is T)
    const char* f_Name;
};

Item* Item_New(const char* n);
void Item_Ctor(Item* self, const char* n);

void Item__Destroy(Item* self);
extern const CS2SX_ClassInfo Item_ClassInfo;
void Item_Gc(void* self, CS2SX_GcVisit visit);
extern const CS2SX_GcKind Item_GcKind;
void Item_Free(Item* self);
Item* Item_Retain(Item* self);
struct Rec
{
    int _rc;
    int* f_Data;
    const char** f_Names;
};

Rec* Rec_New(int* Data, const char** Names);
void Rec_Free(Rec* self);
Rec* Rec_Retain(Rec* self);
extern const CS2SX_ClassInfo Rec_ClassInfo;
int Rec_Equals(Rec* a, Rec* b);
const char* Rec_ToString(Rec* self);

// C# value-type struct: Bag
typedef struct Bag {
    int* Vals;
    const char* Tag;
} Bag;
#ifndef CS2SX_Nullable_Bag_DEFINED
#define CS2SX_Nullable_Bag_DEFINED
typedef struct Nullable_Bag { Bag value; int has; } Nullable_Bag;
#endif
int Bag_Equals(Bag a, Bag b);
void Bag_Keep(Bag* s);
void Bag_Drop(Bag* s);
void Bag_Gc(Bag* s, CS2SX_GcVisit visit);
static inline Bag Bag_KeepV(Bag v) { Bag_Keep(&v); return v; }
static inline void Bag_DropV(Bag v) { Bag_Drop(&v); }
#ifndef CS2SX_LIST_Bag_DEFINED
#define CS2SX_LIST_Bag_DEFINED
CS2SX_LIST_DEFINE_HOOK_EQ(Bag, Bag, Bag_KeepV, Bag_DropV, Bag_Equals)
#endif

struct Has
{
    int _rc;
    void (*_dtor)(void* self);   // __Destroy of the dynamic type
    void (*_gc)(void* self, CS2SX_GcVisit visit);   // _Gc of the dynamic type
    const CS2SX_ClassInfo* _class;   // run-time type (x is T)
    /* implements IHas */
    int* f_Data;
};

Has* Has_New(void);
void Has_Ctor(Has* self);

void Has__Destroy(Has* self);
extern const CS2SX_ClassInfo Has_ClassInfo;
void Has_Gc(void* self, CS2SX_GcVisit visit);
extern const CS2SX_GcKind Has_GcKind;
void Has_Free(Has* self);
Has* Has_Retain(Has* self);
extern IHas_vtable Has_IHas_vtable_instance;
Has* Has_Retain(Has* self);
void Has_Free(Has* self);
extern const CS2SX_GcKind Has_GcKind;
extern const CS2SX_ClassInfo Has_ClassInfo;
static inline IHas* Has_as_IHas(Has* self)
{
    return (IHas*)CS2SX_Iface_Wrap(sizeof(IHas), &Has_IHas_vtable_instance, self, (void* (*)(void*))Has_Retain, (CS2SX_FreeFn)Has_Free, &Has_GcKind, &Has_ClassInfo);
}

struct Node
{
    int _rc;
    void (*_dtor)(void* self);   // __Destroy of the dynamic type
    void (*_gc)(void* self, CS2SX_GcVisit visit);   // _Gc of the dynamic type
    const CS2SX_ClassInfo* _class;   // run-time type (x is T)
    Node** f_Kids;
    int f_V;
};

Node* Node_New(void);
void Node_Ctor(Node* self);

void Node__Destroy(Node* self);
extern const CS2SX_ClassInfo Node_ClassInfo;
void Node_Gc(void* self, CS2SX_GcVisit visit);
extern const CS2SX_GcKind Node_GcKind;
void Node_Free(Node* self);
Node* Node_Retain(Node* self);
struct ArrayMemoryApp
{
    SwitchApp base;
    Item** f_items;
    const char** f_names;
    int** f_jag;
    Func_int_t f_f;
    Rec* f_rec;
    Bag f_bag;
    IHas* f_has;
    const char** f_parts;
    Item** f_copy;
    int* f_grow;
    int f_frame;
    long long f_a;
    long long f_b;
};

extern int* ArrayMemoryApp_s_arr;
extern int ArrayMemoryApp_n;
extern const char** ArrayMemoryApp_Keep;
extern int ArrayMemoryApp_sink;
void ArrayMemoryApp_Init(ArrayMemoryApp* self);
int* ArrayMemoryApp_Make(int k);
int ArrayMemoryApp_Sum(int* xs);
void ArrayMemoryApp_Store(const char** xs);
void ArrayMemoryApp_OnInit(ArrayMemoryApp* self);
void ArrayMemoryApp_Op(ArrayMemoryApp* self, int ph);
void ArrayMemoryApp_OnFrame(ArrayMemoryApp* self);

void ArrayMemoryApp_Free(ArrayMemoryApp* self);


#endif
