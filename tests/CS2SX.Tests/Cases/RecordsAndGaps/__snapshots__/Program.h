#pragma once
#ifndef CS2SX_PROGRAM_H
#define CS2SX_PROGRAM_H

#include "_forward.h"
#include "_interfaces.h"
#include "_generics.h"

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
struct Cat
{
    Animal base;
};

Cat* Cat_New(const char* Name);
void Cat_Ctor(Cat* self, const char* Name);
const char* Cat_Sound(Cat* self);
void Cat_Deconstruct(Cat* self, const char** recDName);
const char* Cat_RecPrintMembers(Cat* self);
const char* Cat_ToString(Cat* self);
int Cat_RecKind(Cat* self);
int Cat_Equals(Cat* self, Cat* recO);
int Cat_op_eq(Cat* recA, Cat* recB);
int Cat_op_ne(Cat* recA, Cat* recB);

void Cat__Destroy(Cat* self);
extern const CS2SX_ClassInfo Cat_ClassInfo;
void Cat_Gc(void* self, CS2SX_GcVisit visit);
void Cat_Free(Cat* self);
Cat* Cat_Retain(Cat* self);
typedef struct Point_vtable
{
    const char* (*RecPrintMembers)(void* self);
    int (*RecKind)(void* self);
} Point_vtable;

struct Point
{
    int _rc;
    void (*_dtor)(void* self);   // __Destroy of the dynamic type
    void (*_gc)(void* self, CS2SX_GcVisit visit);   // _Gc of the dynamic type
    const CS2SX_ClassInfo* _class;   // run-time type (x is T)
    Point_vtable* vtable;
    int f_X;
    int f_Y;
};

Point* Point_New(int X, int Y);
void Point_Ctor(Point* self, int X, int Y);
void Point_Deconstruct(Point* self, int* recDX, int* recDY);
const char* Point_RecPrintMembers(Point* self);
const char* Point_ToString(Point* self);
int Point_RecKind(Point* self);
int Point_Equals(Point* self, Point* recO);
int Point_op_eq(Point* recA, Point* recB);
int Point_op_ne(Point* recA, Point* recB);

void Point__Destroy(Point* self);
extern const CS2SX_ClassInfo Point_ClassInfo;
void Point_Gc(void* self, CS2SX_GcVisit visit);
extern const CS2SX_GcKind Point_GcKind;
void Point_Free(Point* self);
Point* Point_Retain(Point* self);
typedef struct Tag_vtable
{
    const char* (*RecPrintMembers)(void* self);
    int (*RecKind)(void* self);
} Tag_vtable;

struct Tag
{
    int _rc;
    void (*_dtor)(void* self);   // __Destroy of the dynamic type
    void (*_gc)(void* self, CS2SX_GcVisit visit);   // _Gc of the dynamic type
    const CS2SX_ClassInfo* _class;   // run-time type (x is T)
    Tag_vtable* vtable;
    const char* f_Label;
};

Tag* Tag_New(const char* Label);
void Tag_Ctor(Tag* self, const char* Label);
void Tag_Deconstruct(Tag* self, const char** recDLabel);
const char* Tag_RecPrintMembers(Tag* self);
const char* Tag_ToString(Tag* self);
int Tag_RecKind(Tag* self);
int Tag_Equals(Tag* self, Tag* recO);
int Tag_op_eq(Tag* recA, Tag* recB);
int Tag_op_ne(Tag* recA, Tag* recB);

void Tag__Destroy(Tag* self);
extern const CS2SX_ClassInfo Tag_ClassInfo;
void Tag_Gc(void* self, CS2SX_GcVisit visit);
extern const CS2SX_GcKind Tag_GcKind;
void Tag_Free(Tag* self);
Tag* Tag_Retain(Tag* self);
struct Counter
{
    int _rc;
    void (*_dtor)(void* self);   // __Destroy of the dynamic type
    void (*_gc)(void* self, CS2SX_GcVisit visit);   // _Gc of the dynamic type
    const CS2SX_ClassInfo* _class;   // run-time type (x is T)
    int f_Value;
};

Counter* Counter_New(void);
void Counter_Ctor(Counter* self);
void Counter_Hit(Counter* self);
Counter* Counter_op_add(Counter* c, int n);

void Counter__Destroy(Counter* self);
extern const CS2SX_ClassInfo Counter_ClassInfo;
void Counter_Gc(void* self, CS2SX_GcVisit visit);
extern const CS2SX_GcKind Counter_GcKind;
void Counter_Free(Counter* self);
Counter* Counter_Retain(Counter* self);
struct Repo_int
{
    int _rc;
    void (*_dtor)(void* self);   // __Destroy of the dynamic type
    void (*_gc)(void* self, CS2SX_GcVisit visit);   // _Gc of the dynamic type
    const CS2SX_ClassInfo* _class;   // run-time type (x is T)
    /* implements IRepo_int */
    List_int* f_l;
};

Repo_int* Repo_int_New(void);
void Repo_int_Ctor(Repo_int* self);
void Repo_int_Put(Repo_int* self, int x);
int Repo_int_Get(Repo_int* self, int i);

void Repo_int__Destroy(Repo_int* self);
extern const CS2SX_ClassInfo Repo_int_ClassInfo;
void Repo_int_Gc(void* self, CS2SX_GcVisit visit);
extern const CS2SX_GcKind Repo_int_GcKind;
void Repo_int_Free(Repo_int* self);
Repo_int* Repo_int_Retain(Repo_int* self);
int Repo_int_get_Count(Repo_int* self);
extern IRepo_int_vtable Repo_int_IRepo_int_vtable_instance;
Repo_int* Repo_int_Retain(Repo_int* self);
void Repo_int_Free(Repo_int* self);
extern const CS2SX_GcKind Repo_int_GcKind;
extern const CS2SX_ClassInfo Repo_int_ClassInfo;
static inline IRepo_int* Repo_int_as_IRepo_int(Repo_int* self)
{
    return (IRepo_int*)CS2SX_Iface_Wrap(sizeof(IRepo_int), &Repo_int_IRepo_int_vtable_instance, self, (void* (*)(void*))Repo_int_Retain, (CS2SX_FreeFn)Repo_int_Free, &Repo_int_GcKind, &Repo_int_ClassInfo);
}

struct Repo_str
{
    int _rc;
    void (*_dtor)(void* self);   // __Destroy of the dynamic type
    void (*_gc)(void* self, CS2SX_GcVisit visit);   // _Gc of the dynamic type
    const CS2SX_ClassInfo* _class;   // run-time type (x is T)
    /* implements IRepo_str */
    List_str* f_l;
};

Repo_str* Repo_str_New(void);
void Repo_str_Ctor(Repo_str* self);
void Repo_str_Put(Repo_str* self, const char* x);
const char* Repo_str_Get(Repo_str* self, int i);

void Repo_str__Destroy(Repo_str* self);
extern const CS2SX_ClassInfo Repo_str_ClassInfo;
void Repo_str_Gc(void* self, CS2SX_GcVisit visit);
extern const CS2SX_GcKind Repo_str_GcKind;
void Repo_str_Free(Repo_str* self);
Repo_str* Repo_str_Retain(Repo_str* self);
int Repo_str_get_Count(Repo_str* self);
extern IRepo_str_vtable Repo_str_IRepo_str_vtable_instance;
Repo_str* Repo_str_Retain(Repo_str* self);
void Repo_str_Free(Repo_str* self);
extern const CS2SX_GcKind Repo_str_GcKind;
extern const CS2SX_ClassInfo Repo_str_ClassInfo;
static inline IRepo_str* Repo_str_as_IRepo_str(Repo_str* self)
{
    return (IRepo_str*)CS2SX_Iface_Wrap(sizeof(IRepo_str), &Repo_str_IRepo_str_vtable_instance, self, (void* (*)(void*))Repo_str_Retain, (CS2SX_FreeFn)Repo_str_Free, &Repo_str_GcKind, &Repo_str_ClassInfo);
}

extern int Cfg_calls;
extern int Cfg_Max;
extern const char* Cfg_Name;
int Cfg_Compute();

int Cfg_get_Calls();
struct RecordsAndGapsApp
{
    SwitchApp base;
};

void RecordsAndGapsApp_Init(RecordsAndGapsApp* self);
Point* RecordsAndGapsApp_Make();
const char* RecordsAndGapsApp_Describe(void* o);
int RecordsAndGapsApp_Total(IRepo_int* r);
void RecordsAndGapsApp_OnInit(RecordsAndGapsApp* self);

void RecordsAndGapsApp_Free(RecordsAndGapsApp* self);
Dog* CS2SX_With_Of_Dog(Dog* x, Func_Dog_Dog_t f);
Point* CS2SX_With_Of_Point(Point* x, Func_Point_Point_t f);



#endif
