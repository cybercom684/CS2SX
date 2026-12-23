#include <stdlib.h>
#include "_generics.h"
#include "_interfaces.h"
#include "Program.h"

static Animal_vtable Animal_vtable_instance =
{
    .RecPrintMembers = (const char*(*)(void*))Animal_RecPrintMembers,
    .RecKind = (int(*)(void*))Animal_RecKind,
};

void Animal_Ctor(Animal* self, const char* Name)
{
    CS2SX_TRACE("Animal..ctor", "Program.cs");
    CS2SX_LINE(10);
    CS2SX_STR_STORE(self->f_Name, Name);
}

Animal* Animal_New(const char* Name)
{
    Animal* self = (Animal*)calloc(1, sizeof(Animal));
    if (!self) return NULL;
    self->_rc = 1;
    self->_dtor = (void (*)(void*))Animal__Destroy;
    self->_gc = Animal_Gc;
    self->_class = &Animal_ClassInfo;
    self->vtable = &Animal_vtable_instance;
    Animal_Ctor(self, Name);
    CS2SX_ReleaseLater(self, (CS2SX_FreeFn)Animal_Free);
    return self;
}

int Animal_op_eq(Animal* recA, Animal* recB)
{
    return ((const void*)(recA) == (const void*)(recB)) || (!(recA == NULL) && Animal_Equals(CS2SX_NN(recA), recB));
}

int Animal_op_ne(Animal* recA, Animal* recB)
{
    return !(Animal_op_eq(recA, recB));
}

void Animal_Deconstruct(Animal* self, const char** recDName)
{
    CS2SX_TRACE("Animal.Deconstruct", "Program.cs");
    CS2SX_LINE(10);
    *recDName = self->f_Name;
}

const char* Animal_RecPrintMembers(Animal* self)
{
    CS2SX_TRACE("Animal.RecPrintMembers", "Program.cs");
    CS2SX_LINE(10);
    char* _sb0 = _cs2sx_next_buf();
    _sb0 = CS2SX_Format(_sb0, "Name = %s", self->f_Name);
    return _sb0;
}

const char* Animal_ToString(Animal* self)
{
    CS2SX_TRACE("Animal.ToString", "Program.cs");
    CS2SX_LINE(10);
    const char* recM = self->vtable->RecPrintMembers(self);
    CS2SX_LINE(10);
    return (CS2SX_Str16Len(CS2SX_NN(recM)) == 0 ? "Animal { }" : ({ char* _sb1 = _cs2sx_next_buf(); _sb1 = CS2SX_Format(_sb1, "Animal { %s }", recM); _sb1; }));
}

int Animal_RecKind(Animal* self)
{
    CS2SX_TRACE("Animal.RecKind", "Program.cs");
    CS2SX_LINE(10);
    return 1;
}

int Animal_Equals(Animal* self, Animal* recO)
{
    CS2SX_TRACE("Animal.Equals", "Program.cs");
    CS2SX_LINE(10);
    return !(recO == NULL) && self->vtable->RecKind(self) == ({ __auto_type _cs2sx_r = CS2SX_NN(recO); _cs2sx_r->vtable->RecKind(_cs2sx_r); }) && CS2SX_strcmp_safe(self->f_Name, CS2SX_NN(recO)->f_Name) == 0;
}

const CS2SX_ClassInfo Animal_ClassInfo = { "Animal", NULL, (const char* (*)(void*))Animal_ToString };

void Animal_Gc(void* _self, CS2SX_GcVisit visit)
{
    Animal* self = (Animal*)_self; (void)self;
}

static void Animal_GcDyn(void* self, CS2SX_GcVisit visit) { ((Animal*)self)->_gc(self, visit); }
const CS2SX_GcKind Animal_GcKind = { offsetof(Animal, _rc), Animal_GcDyn, (CS2SX_FreeFn)Animal_Free };

void Animal__Destroy(Animal* self)
{
    CS2SX_StrDrop(self->f_Name); self->f_Name = NULL;
}

void Animal_Free(Animal* self)
{
    if (!self) return;
    Animal* _o = (Animal*)self;
    if (--_o->_rc > 0) { CS2SX_GcSuspect(_o, &Animal_GcKind); return; }
    CS2SX_GcForget(_o);
    _o->_dtor(_o);
    free(_o);
}

Animal* Animal_Retain(Animal* self)
{
    if (self) ((Animal*)self)->_rc++;
    return self;
}

static Animal_vtable Dog_vtable_instance;

void Dog_Ctor(Dog* self, const char* Name, int Age)
{
    CS2SX_TRACE("Dog..ctor", "Program.cs");
    Animal_Ctor((Animal*)self, Name);
    CS2SX_LINE(11);
    self->f_Age = Age;
}

Dog* Dog_New(const char* Name, int Age)
{
    Dog* self = (Dog*)calloc(1, sizeof(Dog));
    if (!self) return NULL;
    self->base._rc = 1;
    self->base._dtor = (void (*)(void*))Dog__Destroy;
    self->base._gc = Dog_Gc;
    self->base._class = &Dog_ClassInfo;
    self->base.vtable = &Dog_vtable_instance;
    Dog_Ctor(self, Name, Age);
    CS2SX_ReleaseLater(self, (CS2SX_FreeFn)Dog_Free);
    return self;
}

int Dog_op_eq(Dog* recA, Dog* recB)
{
    return ((const void*)(recA) == (const void*)(recB)) || (!(recA == NULL) && Dog_Equals(CS2SX_NN(recA), recB));
}

int Dog_op_ne(Dog* recA, Dog* recB)
{
    return !(Dog_op_eq(recA, recB));
}

const char* Dog_Sound(Dog* self)
{
    CS2SX_TRACE("Dog.Sound", "Program.cs");
    CS2SX_LINE(11);
    return "Wuff";
}

void Dog_Deconstruct(Dog* self, const char** recDName, int* recDAge)
{
    CS2SX_TRACE("Dog.Deconstruct", "Program.cs");
    CS2SX_LINE(11);
    *recDName = self->base.f_Name;
    CS2SX_LINE(11);
    *recDAge = self->f_Age;
}

const char* Dog_RecPrintMembers(Dog* self)
{
    CS2SX_TRACE("Dog.RecPrintMembers", "Program.cs");
    CS2SX_LINE(11);
    char* _sb0 = _cs2sx_next_buf();
    _sb0 = CS2SX_Format(_sb0, "%s, Age = %d", Animal_RecPrintMembers(((Animal*)self)), self->f_Age);
    return _sb0;
}

const char* Dog_ToString(Dog* self)
{
    CS2SX_TRACE("Dog.ToString", "Program.cs");
    CS2SX_LINE(11);
    const char* recM = self->base.vtable->RecPrintMembers(self);
    CS2SX_LINE(11);
    return (CS2SX_Str16Len(CS2SX_NN(recM)) == 0 ? "Dog { }" : ({ char* _sb1 = _cs2sx_next_buf(); _sb1 = CS2SX_Format(_sb1, "Dog { %s }", recM); _sb1; }));
}

int Dog_RecKind(Dog* self)
{
    CS2SX_TRACE("Dog.RecKind", "Program.cs");
    CS2SX_LINE(11);
    return 2;
}

int Dog_Equals(Dog* self, Dog* recO)
{
    CS2SX_TRACE("Dog.Equals", "Program.cs");
    CS2SX_LINE(11);
    return !(recO == NULL) && Animal_Equals(((Animal*)self), (Animal*)recO) && self->f_Age == CS2SX_NN(recO)->f_Age;
}

const CS2SX_ClassInfo Dog_ClassInfo = { "Dog", &Animal_ClassInfo, (const char* (*)(void*))Dog_ToString };

void Dog_Gc(void* _self, CS2SX_GcVisit visit)
{
    Dog* self = (Dog*)_self; (void)self;
    Animal_Gc(_self, visit);
}

void Dog__Destroy(Dog* self)
{
    Animal__Destroy((Animal*)self);
}

void Dog_Free(Dog* self)
{
    if (!self) return;
    Animal* _o = (Animal*)self;
    if (--_o->_rc > 0) { CS2SX_GcSuspect(_o, &Animal_GcKind); return; }
    CS2SX_GcForget(_o);
    _o->_dtor(_o);
    free(_o);
}

Dog* Dog_Retain(Dog* self)
{
    if (self) ((Animal*)self)->_rc++;
    return self;
}

static Animal_vtable Dog_vtable_instance =
{
    .Sound = (const char*(*)(void*))Dog_Sound,
    .RecPrintMembers = (const char*(*)(void*))Dog_RecPrintMembers,
    .RecKind = (int(*)(void*))Dog_RecKind,
};

static Animal_vtable Cat_vtable_instance;

void Cat_Ctor(Cat* self, const char* Name)
{
    CS2SX_TRACE("Cat..ctor", "Program.cs");
    Animal_Ctor((Animal*)self, Name);
}

Cat* Cat_New(const char* Name)
{
    Cat* self = (Cat*)calloc(1, sizeof(Cat));
    if (!self) return NULL;
    self->base._rc = 1;
    self->base._dtor = (void (*)(void*))Cat__Destroy;
    self->base._gc = Cat_Gc;
    self->base._class = &Cat_ClassInfo;
    self->base.vtable = &Cat_vtable_instance;
    Cat_Ctor(self, Name);
    CS2SX_ReleaseLater(self, (CS2SX_FreeFn)Cat_Free);
    return self;
}

int Cat_op_eq(Cat* recA, Cat* recB)
{
    return ((const void*)(recA) == (const void*)(recB)) || (!(recA == NULL) && Cat_Equals(CS2SX_NN(recA), recB));
}

int Cat_op_ne(Cat* recA, Cat* recB)
{
    return !(Cat_op_eq(recA, recB));
}

const char* Cat_Sound(Cat* self)
{
    CS2SX_TRACE("Cat.Sound", "Program.cs");
    CS2SX_LINE(12);
    return "Miau";
}

void Cat_Deconstruct(Cat* self, const char** recDName)
{
    CS2SX_TRACE("Cat.Deconstruct", "Program.cs");
    CS2SX_LINE(12);
    *recDName = self->base.f_Name;
}

const char* Cat_RecPrintMembers(Cat* self)
{
    CS2SX_TRACE("Cat.RecPrintMembers", "Program.cs");
    CS2SX_LINE(12);
    return Animal_RecPrintMembers(((Animal*)self));
}

const char* Cat_ToString(Cat* self)
{
    CS2SX_TRACE("Cat.ToString", "Program.cs");
    CS2SX_LINE(12);
    const char* recM = self->base.vtable->RecPrintMembers(self);
    CS2SX_LINE(12);
    return (CS2SX_Str16Len(CS2SX_NN(recM)) == 0 ? "Cat { }" : ({ char* _sb0 = _cs2sx_next_buf(); _sb0 = CS2SX_Format(_sb0, "Cat { %s }", recM); _sb0; }));
}

int Cat_RecKind(Cat* self)
{
    CS2SX_TRACE("Cat.RecKind", "Program.cs");
    CS2SX_LINE(12);
    return 3;
}

int Cat_Equals(Cat* self, Cat* recO)
{
    CS2SX_TRACE("Cat.Equals", "Program.cs");
    CS2SX_LINE(12);
    return !(recO == NULL) && Animal_Equals(((Animal*)self), (Animal*)recO);
}

const CS2SX_ClassInfo Cat_ClassInfo = { "Cat", &Animal_ClassInfo, (const char* (*)(void*))Cat_ToString };

void Cat_Gc(void* _self, CS2SX_GcVisit visit)
{
    Cat* self = (Cat*)_self; (void)self;
    Animal_Gc(_self, visit);
}

void Cat__Destroy(Cat* self)
{
    Animal__Destroy((Animal*)self);
}

void Cat_Free(Cat* self)
{
    if (!self) return;
    Animal* _o = (Animal*)self;
    if (--_o->_rc > 0) { CS2SX_GcSuspect(_o, &Animal_GcKind); return; }
    CS2SX_GcForget(_o);
    _o->_dtor(_o);
    free(_o);
}

Cat* Cat_Retain(Cat* self)
{
    if (self) ((Animal*)self)->_rc++;
    return self;
}

static Animal_vtable Cat_vtable_instance =
{
    .Sound = (const char*(*)(void*))Cat_Sound,
    .RecPrintMembers = (const char*(*)(void*))Cat_RecPrintMembers,
    .RecKind = (int(*)(void*))Cat_RecKind,
};

static Point_vtable Point_vtable_instance =
{
    .RecPrintMembers = (const char*(*)(void*))Point_RecPrintMembers,
    .RecKind = (int(*)(void*))Point_RecKind,
};

void Point_Ctor(Point* self, int X, int Y)
{
    CS2SX_TRACE("Point..ctor", "Program.cs");
    CS2SX_LINE(13);
    self->f_X = X;
    CS2SX_LINE(13);
    self->f_Y = Y;
}

Point* Point_New(int X, int Y)
{
    Point* self = (Point*)calloc(1, sizeof(Point));
    if (!self) return NULL;
    self->_rc = 1;
    self->_dtor = (void (*)(void*))Point__Destroy;
    self->_gc = Point_Gc;
    self->_class = &Point_ClassInfo;
    self->vtable = &Point_vtable_instance;
    Point_Ctor(self, X, Y);
    CS2SX_ReleaseLater(self, (CS2SX_FreeFn)Point_Free);
    return self;
}

int Point_op_eq(Point* recA, Point* recB)
{
    return ((const void*)(recA) == (const void*)(recB)) || (!(recA == NULL) && Point_Equals(CS2SX_NN(recA), recB));
}

int Point_op_ne(Point* recA, Point* recB)
{
    return !(Point_op_eq(recA, recB));
}

void Point_Deconstruct(Point* self, int* recDX, int* recDY)
{
    CS2SX_TRACE("Point.Deconstruct", "Program.cs");
    CS2SX_LINE(13);
    *recDX = self->f_X;
    CS2SX_LINE(13);
    *recDY = self->f_Y;
}

const char* Point_RecPrintMembers(Point* self)
{
    CS2SX_TRACE("Point.RecPrintMembers", "Program.cs");
    CS2SX_LINE(13);
    char* _sb0 = _cs2sx_next_buf();
    _sb0 = CS2SX_Format(_sb0, "X = %d, Y = %d", self->f_X, self->f_Y);
    return _sb0;
}

const char* Point_ToString(Point* self)
{
    CS2SX_TRACE("Point.ToString", "Program.cs");
    CS2SX_LINE(13);
    const char* recM = self->vtable->RecPrintMembers(self);
    CS2SX_LINE(13);
    return (CS2SX_Str16Len(CS2SX_NN(recM)) == 0 ? "Point { }" : ({ char* _sb1 = _cs2sx_next_buf(); _sb1 = CS2SX_Format(_sb1, "Point { %s }", recM); _sb1; }));
}

int Point_RecKind(Point* self)
{
    CS2SX_TRACE("Point.RecKind", "Program.cs");
    CS2SX_LINE(13);
    return 4;
}

int Point_Equals(Point* self, Point* recO)
{
    CS2SX_TRACE("Point.Equals", "Program.cs");
    CS2SX_LINE(13);
    return !(recO == NULL) && self->vtable->RecKind(self) == ({ __auto_type _cs2sx_r = CS2SX_NN(recO); _cs2sx_r->vtable->RecKind(_cs2sx_r); }) && self->f_X == CS2SX_NN(recO)->f_X && self->f_Y == CS2SX_NN(recO)->f_Y;
}

const CS2SX_ClassInfo Point_ClassInfo = { "Point", NULL, (const char* (*)(void*))Point_ToString };

void Point_Gc(void* _self, CS2SX_GcVisit visit)
{
    Point* self = (Point*)_self; (void)self;
}

static void Point_GcDyn(void* self, CS2SX_GcVisit visit) { ((Point*)self)->_gc(self, visit); }
const CS2SX_GcKind Point_GcKind = { offsetof(Point, _rc), Point_GcDyn, (CS2SX_FreeFn)Point_Free };

void Point__Destroy(Point* self)
{
}

void Point_Free(Point* self)
{
    if (!self) return;
    Point* _o = (Point*)self;
    if (--_o->_rc > 0) { CS2SX_GcSuspect(_o, &Point_GcKind); return; }
    CS2SX_GcForget(_o);
    _o->_dtor(_o);
    free(_o);
}

Point* Point_Retain(Point* self)
{
    if (self) ((Point*)self)->_rc++;
    return self;
}

static Tag_vtable Tag_vtable_instance =
{
    .RecPrintMembers = (const char*(*)(void*))Tag_RecPrintMembers,
    .RecKind = (int(*)(void*))Tag_RecKind,
};

void Tag_Ctor(Tag* self, const char* Label)
{
    CS2SX_TRACE("Tag..ctor", "Program.cs");
    CS2SX_LINE(14);
    CS2SX_STR_STORE(self->f_Label, Label);
}

Tag* Tag_New(const char* Label)
{
    Tag* self = (Tag*)calloc(1, sizeof(Tag));
    if (!self) return NULL;
    self->_rc = 1;
    self->_dtor = (void (*)(void*))Tag__Destroy;
    self->_gc = Tag_Gc;
    self->_class = &Tag_ClassInfo;
    self->vtable = &Tag_vtable_instance;
    Tag_Ctor(self, Label);
    CS2SX_ReleaseLater(self, (CS2SX_FreeFn)Tag_Free);
    return self;
}

int Tag_op_eq(Tag* recA, Tag* recB)
{
    return ((const void*)(recA) == (const void*)(recB)) || (!(recA == NULL) && Tag_Equals(CS2SX_NN(recA), recB));
}

int Tag_op_ne(Tag* recA, Tag* recB)
{
    return !(Tag_op_eq(recA, recB));
}

void Tag_Deconstruct(Tag* self, const char** recDLabel)
{
    CS2SX_TRACE("Tag.Deconstruct", "Program.cs");
    CS2SX_LINE(14);
    *recDLabel = self->f_Label;
}

const char* Tag_RecPrintMembers(Tag* self)
{
    CS2SX_TRACE("Tag.RecPrintMembers", "Program.cs");
    CS2SX_LINE(14);
    char* _sb0 = _cs2sx_next_buf();
    _sb0 = CS2SX_Format(_sb0, "Label = %s", self->f_Label);
    return _sb0;
}

const char* Tag_ToString(Tag* self)
{
    CS2SX_TRACE("Tag.ToString", "Program.cs");
    CS2SX_LINE(14);
    const char* recM = self->vtable->RecPrintMembers(self);
    CS2SX_LINE(14);
    return (CS2SX_Str16Len(CS2SX_NN(recM)) == 0 ? "Tag { }" : ({ char* _sb1 = _cs2sx_next_buf(); _sb1 = CS2SX_Format(_sb1, "Tag { %s }", recM); _sb1; }));
}

int Tag_RecKind(Tag* self)
{
    CS2SX_TRACE("Tag.RecKind", "Program.cs");
    CS2SX_LINE(14);
    return 5;
}

int Tag_Equals(Tag* self, Tag* recO)
{
    CS2SX_TRACE("Tag.Equals", "Program.cs");
    CS2SX_LINE(14);
    return !(recO == NULL) && self->vtable->RecKind(self) == ({ __auto_type _cs2sx_r = CS2SX_NN(recO); _cs2sx_r->vtable->RecKind(_cs2sx_r); }) && CS2SX_strcmp_safe(self->f_Label, CS2SX_NN(recO)->f_Label) == 0;
}

const CS2SX_ClassInfo Tag_ClassInfo = { "Tag", NULL, (const char* (*)(void*))Tag_ToString };

void Tag_Gc(void* _self, CS2SX_GcVisit visit)
{
    Tag* self = (Tag*)_self; (void)self;
}

static void Tag_GcDyn(void* self, CS2SX_GcVisit visit) { ((Tag*)self)->_gc(self, visit); }
const CS2SX_GcKind Tag_GcKind = { offsetof(Tag, _rc), Tag_GcDyn, (CS2SX_FreeFn)Tag_Free };

void Tag__Destroy(Tag* self)
{
    CS2SX_StrDrop(self->f_Label); self->f_Label = NULL;
}

void Tag_Free(Tag* self)
{
    if (!self) return;
    Tag* _o = (Tag*)self;
    if (--_o->_rc > 0) { CS2SX_GcSuspect(_o, &Tag_GcKind); return; }
    CS2SX_GcForget(_o);
    _o->_dtor(_o);
    free(_o);
}

Tag* Tag_Retain(Tag* self)
{
    if (self) ((Tag*)self)->_rc++;
    return self;
}

void Counter_Ctor(Counter* self)
{
    CS2SX_TRACE("Counter..ctor", "Program.cs");
}

Counter* Counter_New(void)
{
    Counter* self = (Counter*)calloc(1, sizeof(Counter));
    if (!self) return NULL;
    self->_rc = 1;
    self->_dtor = (void (*)(void*))Counter__Destroy;
    self->_gc = Counter_Gc;
    self->_class = &Counter_ClassInfo;
    Counter_Ctor(self);
    CS2SX_ReleaseLater(self, (CS2SX_FreeFn)Counter_Free);
    return self;
}

Counter* Counter_op_add(Counter* c, int n)
{
    CS2SX_LINE(20);
    Counter* r = Counter_New();
    CS2SX_LINE(20);
    r->f_Value = CS2SX_NN(c)->f_Value + n;
    CS2SX_LINE(20);
    return r;
}

void Counter_Hit(Counter* self)
{
    CS2SX_TRACE("Counter.Hit", "Program.cs");
    CS2SX_LINE(19);
    self->f_Value++;
    CS2SX_LINE(19);
    ++self->f_Value;
}

const CS2SX_ClassInfo Counter_ClassInfo = { "Counter", NULL, NULL };

void Counter_Gc(void* _self, CS2SX_GcVisit visit)
{
    Counter* self = (Counter*)_self; (void)self;
}

static void Counter_GcDyn(void* self, CS2SX_GcVisit visit) { ((Counter*)self)->_gc(self, visit); }
const CS2SX_GcKind Counter_GcKind = { offsetof(Counter, _rc), Counter_GcDyn, (CS2SX_FreeFn)Counter_Free };

void Counter__Destroy(Counter* self)
{
}

void Counter_Free(Counter* self)
{
    if (!self) return;
    Counter* _o = (Counter*)self;
    if (--_o->_rc > 0) { CS2SX_GcSuspect(_o, &Counter_GcKind); return; }
    CS2SX_GcForget(_o);
    _o->_dtor(_o);
    free(_o);
}

Counter* Counter_Retain(Counter* self)
{
    if (self) ((Counter*)self)->_rc++;
    return self;
}

void Repo_int_Ctor(Repo_int* self)
{
    CS2SX_TRACE("Repo_int..ctor", "Program.cs");
    self->f_l = List_int_Retain(List_int_New());
}

Repo_int* Repo_int_New(void)
{
    Repo_int* self = (Repo_int*)calloc(1, sizeof(Repo_int));
    if (!self) return NULL;
    self->_rc = 1;
    self->_dtor = (void (*)(void*))Repo_int__Destroy;
    self->_gc = Repo_int_Gc;
    self->_class = &Repo_int_ClassInfo;
    Repo_int_Ctor(self);
    CS2SX_ReleaseLater(self, (CS2SX_FreeFn)Repo_int_Free);
    return self;
}

void Repo_int_Put(Repo_int* self, int x)
{
    CS2SX_TRACE("Repo_int.Put", "Program.cs");
    CS2SX_LINE(24);
    List_int_Add(self->f_l, x);
}

int Repo_int_Get(Repo_int* self, int i)
{
    CS2SX_TRACE("Repo_int.Get", "Program.cs");
    CS2SX_LINE(24);
    return List_int_Get(self->f_l, i);
}

const CS2SX_ClassInfo Repo_int_ClassInfo = { "Repo_int", NULL, NULL };

void Repo_int_Gc(void* _self, CS2SX_GcVisit visit)
{
    Repo_int* self = (Repo_int*)_self; (void)self;
}

static void Repo_int_GcDyn(void* self, CS2SX_GcVisit visit) { ((Repo_int*)self)->_gc(self, visit); }
const CS2SX_GcKind Repo_int_GcKind = { offsetof(Repo_int, _rc), Repo_int_GcDyn, (CS2SX_FreeFn)Repo_int_Free };

void Repo_int__Destroy(Repo_int* self)
{
    if (self->f_l) { List_int_Free(self->f_l); self->f_l = NULL; }
}

void Repo_int_Free(Repo_int* self)
{
    if (!self) return;
    Repo_int* _o = (Repo_int*)self;
    if (--_o->_rc > 0) { CS2SX_GcSuspect(_o, &Repo_int_GcKind); return; }
    CS2SX_GcForget(_o);
    _o->_dtor(_o);
    free(_o);
}

Repo_int* Repo_int_Retain(Repo_int* self)
{
    if (self) ((Repo_int*)self)->_rc++;
    return self;
}

int Repo_int_get_Count(Repo_int* self)
{
    CS2SX_TRACE("Repo_int.get_Count", "Program.cs");
    CS2SX_LINE(24);
    return CS2SX_NN(self->f_l)->count;
}

IRepo_int_vtable Repo_int_IRepo_int_vtable_instance =
{
    .Put = (void (*)(void*, int))Repo_int_Put,
    .Get = (int (*)(void*, int))Repo_int_Get,
    .get_Count = (int (*)(void*))Repo_int_get_Count,
};


void Repo_str_Ctor(Repo_str* self)
{
    CS2SX_TRACE("Repo_str..ctor", "Program.cs");
    self->f_l = List_str_Retain(List_str_New());
}

Repo_str* Repo_str_New(void)
{
    Repo_str* self = (Repo_str*)calloc(1, sizeof(Repo_str));
    if (!self) return NULL;
    self->_rc = 1;
    self->_dtor = (void (*)(void*))Repo_str__Destroy;
    self->_gc = Repo_str_Gc;
    self->_class = &Repo_str_ClassInfo;
    Repo_str_Ctor(self);
    CS2SX_ReleaseLater(self, (CS2SX_FreeFn)Repo_str_Free);
    return self;
}

void Repo_str_Put(Repo_str* self, const char* x)
{
    CS2SX_TRACE("Repo_str.Put", "Program.cs");
    CS2SX_LINE(24);
    List_str_Add(self->f_l, x);
}

const char* Repo_str_Get(Repo_str* self, int i)
{
    CS2SX_TRACE("Repo_str.Get", "Program.cs");
    CS2SX_LINE(24);
    return List_str_Get(self->f_l, i);
}

const CS2SX_ClassInfo Repo_str_ClassInfo = { "Repo_str", NULL, NULL };

void Repo_str_Gc(void* _self, CS2SX_GcVisit visit)
{
    Repo_str* self = (Repo_str*)_self; (void)self;
}

static void Repo_str_GcDyn(void* self, CS2SX_GcVisit visit) { ((Repo_str*)self)->_gc(self, visit); }
const CS2SX_GcKind Repo_str_GcKind = { offsetof(Repo_str, _rc), Repo_str_GcDyn, (CS2SX_FreeFn)Repo_str_Free };

void Repo_str__Destroy(Repo_str* self)
{
    if (self->f_l) { List_str_Free(self->f_l); self->f_l = NULL; }
}

void Repo_str_Free(Repo_str* self)
{
    if (!self) return;
    Repo_str* _o = (Repo_str*)self;
    if (--_o->_rc > 0) { CS2SX_GcSuspect(_o, &Repo_str_GcKind); return; }
    CS2SX_GcForget(_o);
    _o->_dtor(_o);
    free(_o);
}

Repo_str* Repo_str_Retain(Repo_str* self)
{
    if (self) ((Repo_str*)self)->_rc++;
    return self;
}

int Repo_str_get_Count(Repo_str* self)
{
    CS2SX_TRACE("Repo_str.get_Count", "Program.cs");
    CS2SX_LINE(24);
    return CS2SX_NN(self->f_l)->count;
}

IRepo_str_vtable Repo_str_IRepo_str_vtable_instance =
{
    .Put = (void (*)(void*, const char*))Repo_str_Put,
    .Get = (const char* (*)(void*, int))Repo_str_Get,
    .get_Count = (int (*)(void*))Repo_str_get_Count,
};


int Cfg_calls;
int Cfg_Max;
__attribute__((constructor)) static void Cfg_Max_Init(void)
{
    Cfg_Max = Cfg_Compute();
}
const char* Cfg_Name;
__attribute__((constructor)) static void Cfg_Name_Init(void)
{
    char* _sb0 = _cs2sx_next_buf();
    _sb0 = CS2SX_Format(_sb0, "N%d", Cfg_Compute());
    Cfg_Name = CS2SX_StrOwn(_sb0);
}
int Cfg_Compute()
{
    CS2SX_TRACE("Cfg.Compute", "Program.cs");
    CS2SX_LINE(29);
    Cfg_calls++;
    CS2SX_LINE(29);
    return 40 + Cfg_calls;
}

int Cfg_get_Calls()
{
    return Cfg_calls;
}

void RecordsAndGapsApp_Init(RecordsAndGapsApp* self)
{
    if (!self) return;
    ((SwitchApp*)self)->OnInit = (void(*)(SwitchApp*))RecordsAndGapsApp_OnInit;
}

Point* RecordsAndGapsApp_Make()
{
    CS2SX_TRACE("RecordsAndGapsApp.Make", "Program.cs");
    CS2SX_LINE(37);
    return Point_New(1, 2);
}

const char* RecordsAndGapsApp_Describe(void* o)
{
    CS2SX_TRACE("RecordsAndGapsApp.Describe", "Program.cs");
    CS2SX_LINE(38);
    return ({ __auto_type _sw_0 = (o); Dog* d = {0}; Tag* t = {0}; ((CS2SX_Obj_Is((void*)(_sw_0), &Dog_ClassInfo) && ((d = ((Dog*)(_sw_0))), 1) && ((Dog*)(_sw_0))->f_Age > 5) ? ({ char* _sb0 = _cs2sx_next_buf();
    _sb0 = CS2SX_Format(_sb0, "old dog %s", CS2SX_NN(d)->base.f_Name); _sb0; }) : (((CS2SX_Obj_Is(_sw_0, &Dog_ClassInfo)) ? (d = ((Dog*)(_sw_0)), 1) : 0) ? ({ char* _sb1 = _cs2sx_next_buf();
    _sb1 = CS2SX_Format(_sb1, "dog %s", CS2SX_NN(d)->base.f_Name); _sb1; }) : (((CS2SX_Obj_Is(_sw_0, &Tag_ClassInfo)) ? (t = ((Tag*)(_sw_0)), 1) : 0) ? ({ char* _sb2 = _cs2sx_next_buf();
    _sb2 = CS2SX_Format(_sb2, "tag %s", CS2SX_NN(t)->f_Label); _sb2; }) : "other"))); });
}

int RecordsAndGapsApp_Total(IRepo_int* r)
{
    CS2SX_TRACE("RecordsAndGapsApp.Total", "Program.cs");
    CS2SX_LINE(45);
    int s = 0;
    CS2SX_LINE(45);
    for (int i = 0; i < IRepo_int_get_Count(r); i++)
    {
        CS2SX_LINE(45);
        s += ({ __auto_type _cs2sx_r = CS2SX_NN(r); _cs2sx_r->vtable->Get(_cs2sx_r->obj, i); });
    }
    CS2SX_LINE(45);
    return s;
}

static Dog* _lambda_0(void* _env, Dog* recW)
{
    CS2SX_TRACE("RecordsAndGapsApp.<lambda>", "Program.cs");
    (void)_env;
    return Dog_New(CS2SX_NN(recW)->base.f_Name, 3);
}

static CS2SX_Delegate _dg_0 = CS2SX_DELEGATE_STATIC(_lambda_0);

static Point* _lambda_1(void* _env, Point* recW)
{
    CS2SX_TRACE("RecordsAndGapsApp.<lambda>", "Program.cs");
    (void)_env;
    return Point_New(CS2SX_NN(recW)->f_X, 9);
}

static CS2SX_Delegate _dg_1 = CS2SX_DELEGATE_STATIC(_lambda_1);

static int _lambda_2(int x)
{
    return x;
}

static CS2SX_DateTime _lambda_3(CS2SX_DateTime x)
{
    return x;
}

static int _lambda_4(CS2SX_DateTime x)
{
    return CS2SX_DT_Part(x, CS2SX_DT_DAY);
}

void RecordsAndGapsApp_OnInit(RecordsAndGapsApp* self)
{
    CS2SX_TRACE("RecordsAndGapsApp.OnInit", "Program.cs");
    CS2SX_LINE(49);
    Animal* a = (Animal*)(Dog_New("Bello", 4));
    CS2SX_LINE(50);
    Dog* d2 = CS2SX_With_Of_Dog(((Dog*)CS2SX_Obj_Cast(a, &Dog_ClassInfo)), (&_dg_0));
    CS2SX_LINE(51);
    char* _sb3 = _cs2sx_next_buf();
    _sb3 = CS2SX_Format(_sb3, "1 %s %d %s %s %s", a->vtable->Sound(a), CS2SX_NN((((Dog*)CS2SX_Obj_Cast(a, &Dog_ClassInfo))))->f_Age, CS2SX_BoolStr((Animal_op_eq(a, ((Animal*)(Dog_New("Bello", 4)))))), CS2SX_Obj_ToString((void*)(a)), CS2SX_Obj_ToString((void*)(d2)));
    const char* _ps_1 = _sb3;
    printf("%s\n", _ps_1 ? _ps_1 : "");
    CS2SX_LINE(52);
    Animal* c = (Animal*)(Cat_New("Tom"));
    CS2SX_LINE(53);
    char* _sb4 = _cs2sx_next_buf();
    _sb4 = CS2SX_Format(_sb4, "2 %s %s %s %s", c->vtable->Sound(c), CS2SX_BoolStr((({ Animal* _cs2sx_to = (Animal*)(c); _cs2sx_to && CS2SX_IsA(_cs2sx_to->_class, &Cat_ClassInfo); }))), CS2SX_BoolStr((({ Animal* _cs2sx_to = (Animal*)(c); _cs2sx_to && CS2SX_IsA(_cs2sx_to->_class, &Dog_ClassInfo); }))), CS2SX_BoolStr((Animal_op_eq(c, ((Animal*)(Cat_New("Tom")))))));
    const char* _ps_2 = _sb4;
    printf("%s\n", _ps_2 ? _ps_2 : "");
    CS2SX_LINE(54);
    char* _sb5 = _cs2sx_next_buf();
    _sb5 = CS2SX_Format(_sb5, "3 %s|%s|%s|%s", RecordsAndGapsApp_Describe(((void*)(Dog_New("Rex", 9)))), RecordsAndGapsApp_Describe(((void*)(Dog_New("Fipps", 2)))), RecordsAndGapsApp_Describe(((void*)(Tag_New("x")))), RecordsAndGapsApp_Describe(CS2SX_Box_I(&CS2SX_Box_Int32, (long long)(5))));
    const char* _ps_3 = _sb5;
    printf("%s\n", _ps_3 ? _ps_3 : "");
    CS2SX_LINE(55);
    Point* p = CS2SX_With_Of_Point(RecordsAndGapsApp_Make(), (&_dg_1));
    CS2SX_LINE(56);
    __auto_type _dec_4 = p;
    int px;
    int py;
    Point_Deconstruct(_dec_4, &px, &py);
    CS2SX_LINE(57);
    char* _sb6 = _cs2sx_next_buf();
    _sb6 = CS2SX_Format(_sb6, "4 %s %d%d %s", CS2SX_Obj_ToString((void*)(p)), px, py, CS2SX_BoolStr((Point_op_eq(p, Point_New(1, 9)))));
    const char* _ps_5 = _sb6;
    printf("%s\n", _ps_5 ? _ps_5 : "");
    CS2SX_LINE(58);
    void* o = ((void*)(Tag_New("b")));
    CS2SX_LINE(59);
    List_voidptr* _list_6 = List_voidptr_New();
    List_voidptr_Add(_list_6, ((void*)(Dog_New("L", 1))));
    List_voidptr_Add(_list_6, ((void*)(Point_New(3, 4))));
    List_voidptr* objs = _list_6;
    CS2SX_LINE(60);
    char* _sb7 = _cs2sx_next_buf();
    _sb7 = CS2SX_Format(_sb7, "5 %s %s %s %s", CS2SX_Obj_ToString(o), CS2SX_BoolStr((CS2SX_Obj_Is(o, &Tag_ClassInfo))), CS2SX_Obj_ToString(List_voidptr_Get(objs, 0)), CS2SX_Obj_ToString(List_voidptr_Get(objs, 1)));
    const char* _ps_7 = _sb7;
    printf("%s\n", _ps_7 ? _ps_7 : "");
    CS2SX_LINE(61);
    Counter* cnt = Counter_New();
    CS2SX_LINE(61);
    Counter_Hit(CS2SX_NN(cnt));
    CS2SX_LINE(61);
    cnt = Counter_op_add(cnt, 2);
    CS2SX_LINE(62);
    char* _sb8 = _cs2sx_next_buf();
    _sb8 = CS2SX_Format(_sb8, "6 %d", CS2SX_NN(cnt)->f_Value);
    const char* _ps_8 = _sb8;
    printf("%s\n", _ps_8 ? _ps_8 : "");
    CS2SX_LINE(64);
    List_List_int* _list_9 = List_List_int_New();
    List_int* _list_10 = List_int_New();
    List_int_Add(_list_10, 1);
    List_int_Add(_list_10, 2);
    List_List_int_Add(_list_9, _list_10);
    List_int* _list_11 = List_int_New();
    List_int_Add(_list_11, 3);
    List_List_int_Add(_list_9, _list_11);
    List_List_int* grid = _list_9;
    CS2SX_LINE(65);
    List_int_Add(List_List_int_Get(grid, 1), 4);
    CS2SX_LINE(66);
    Dict_str_int* _dict_12 = Dict_str_int_New();
    Dict_str_int_Set(_dict_12, "x", 1);
    Dict_str_int* hits = _dict_12;
    CS2SX_LINE(67);
    ({ __auto_type _ic = (hits); __auto_type _ik = ("x"); int _iv = Dict_str_int_Get(_ic, _ik); Dict_str_int_Set(_ic, _ik, _iv + 1); _iv; });
    CS2SX_LINE(67);
    ({ __auto_type _cs2sx_c = hits; __auto_type _cs2sx_k = "x"; Dict_str_int_Set(_cs2sx_c, _cs2sx_k, Dict_str_int_Get(_cs2sx_c, _cs2sx_k) + (5)); });
    CS2SX_LINE(68);
    Queue_int* q = ({ __auto_type _cfs_13 = ((int*)CS2SX_ArrFromInit((int[]){ 1, 2, 3 }, 3, sizeof(int))); Queue_int* _cf_14 = Queue_int_New(); for (int _cfi_15 = 0; _cfi_15 < CS2SX_ArrLen(_cfs_13); _cfi_15++) Queue_int_Enqueue(_cf_14, _cfs_13[_cfi_15]); _cf_14; });
    CS2SX_LINE(69);
    List_int* _list_16 = List_int_New();
    List_int_Add(_list_16, 1);
    List_int_Add(_list_16, 2);
    Stack_int* st = ({ __auto_type _cfs_17 = (_list_16); Stack_int* _cf_18 = Stack_int_New(); for (int _cfi_19 = 0; _cfi_19 < (_cfs_17 ? _cfs_17->count : 0); _cfi_19++) Stack_int_Push(_cf_18, _cfs_17->data[_cfi_19]); _cf_18; });
    CS2SX_LINE(70);
    HashSet_int* hs = ({ __auto_type _cfs_20 = ((int*)CS2SX_ArrFromInit((int[]){ 3, 1, 3 }, 3, sizeof(int))); HashSet_int* _cf_21 = HashSet_int_New(); for (int _cfi_22 = 0; _cfi_22 < CS2SX_ArrLen(_cfs_20); _cfi_22++) HashSet_int_Add(_cf_21, _cfs_20[_cfi_22]); _cf_21; });
    CS2SX_LINE(71);
    List_int* _list_23 = List_int_New();
    List_int_Add(_list_23, 5);
    HashSet_int_UnionWith(hs, ({ __auto_type _cfs_24 = (_list_23); HashSet_int* _cf_25 = HashSet_int_New(); for (int _cfi_26 = 0; _cfi_26 < (_cfs_24 ? _cfs_24->count : 0); _cfi_26++) HashSet_int_Add(_cf_25, _cfs_24->data[_cfi_26]); _cf_25; }));
    CS2SX_LINE(72);
    List_int* _setsrc_32 = ({ __auto_type _cfs_29 = (hs); List_int* _cf_30 = List_int_New(); for (int _cfi_31 = 0; _cfi_31 < (_cfs_29 ? _cfs_29->count : 0); _cfi_31++) List_int_Add(_cf_30, _cfs_29->data[_cfi_31]); _cf_30; });
    List_int* _ord_33 = List_int_New();
    for (int _i_34 = 0; _i_34 < _setsrc_32->count; _i_34++)
      List_int_Add(_ord_33, List_int_Get(_setsrc_32, _i_34));
    for (int _i_34 = 1; _i_34 < _ord_33->count; _i_34++)
    {
        int _otmp_36 = _ord_33->data[_i_34];
        int _j_35 = _i_34 - 1;
        while (_j_35 >= 0 && (_lambda_2(_ord_33->data[_j_35]) != _lambda_2(_otmp_36) ? (_lambda_2(_ord_33->data[_j_35]) > _lambda_2(_otmp_36)) : 0))
          { _ord_33->data[_j_35+1] = _ord_33->data[_j_35]; _j_35--; }
        _ord_33->data[_j_35+1] = _otmp_36;
    }
    char* _sb9 = _cs2sx_next_buf();
    _sb9 = CS2SX_Format(_sb9, "7 %d%d%d %d %s %s %d %s", grid->count, CS2SX_NN(List_List_int_Get(grid, 1))->count, List_int_Get(List_List_int_Get(grid, 1), 1), Dict_str_int_Get(hits, "x"), ({ __auto_type _jsrc_27 = (q); int _jn = (_jsrc_27 ? _jsrc_27->count : 0); CS2SX_JOIN_PTRS(",", _jn, (const char*)CS2SX_Format(_cs2sx_next_buf(), "%d", _jsrc_27->data[(_jsrc_27->head + (_ji)) % _jsrc_27->capacity])); }), ({ __auto_type _jsrc_28 = (st); int _jn = (_jsrc_28 ? _jsrc_28->count : 0); CS2SX_JOIN_PTRS(",", _jn, (const char*)CS2SX_Format(_cs2sx_next_buf(), "%d", _jsrc_28->data[_jsrc_28->count - 1 - (_ji)])); }), hs->count, ({ __auto_type _jsrc_37 = (_ord_33); int _jn = (_jsrc_37 ? _jsrc_37->count : 0); CS2SX_JOIN_PTRS(",", _jn, (const char*)CS2SX_Format(_cs2sx_next_buf(), "%d", _jsrc_37->data[_ji])); }));
    const char* _ps_38 = _sb9;
    printf("%s\n", _ps_38 ? _ps_38 : "");
    CS2SX_LINE(74);
    IRepo_int* r = Repo_int_as_IRepo_int(Repo_int_New());
    CS2SX_LINE(74);
    ({ __auto_type _cs2sx_r = r; _cs2sx_r->vtable->Put(_cs2sx_r->obj, 4); });
    CS2SX_LINE(74);
    ({ __auto_type _cs2sx_r = r; _cs2sx_r->vtable->Put(_cs2sx_r->obj, 5); });
    CS2SX_LINE(75);
    Repo_str* sr = Repo_str_New();
    CS2SX_LINE(75);
    Repo_str_Put(sr, "x");
    CS2SX_LINE(76);
    IRepo_str* si = Repo_str_as_IRepo_str(sr);
    CS2SX_LINE(77);
    char* _sb10 = _cs2sx_next_buf();
    _sb10 = CS2SX_Format(_sb10, "8 %d %d %s %d", IRepo_int_get_Count(r), RecordsAndGapsApp_Total(r), ({ __auto_type _cs2sx_r = CS2SX_NN(si); _cs2sx_r->vtable->Get(_cs2sx_r->obj, 0); }), Repo_str_get_Count(sr));
    const char* _ps_39 = _sb10;
    printf("%s\n", _ps_39 ? _ps_39 : "");
    CS2SX_LINE(78);
    char* _sb11 = _cs2sx_next_buf();
    _sb11 = CS2SX_Format(_sb11, "9 %d %d %s %d", Cfg_Max, Cfg_Max, Cfg_Name, Cfg_get_Calls());
    const char* _ps_40 = _sb11;
    printf("%s\n", _ps_40 ? _ps_40 : "");
    CS2SX_LINE(80);
    List_CS2SX_DateTime* _list_41 = List_CS2SX_DateTime_New();
    List_CS2SX_DateTime_Add(_list_41, CS2SX_DT_New(2024, 1, 3, 0, 0, 0, 0));
    List_CS2SX_DateTime_Add(_list_41, CS2SX_DT_New(2024, 1, 1, 0, 0, 0, 0));
    List_CS2SX_DateTime* days = _list_41;
    CS2SX_LINE(81);
    List_CS2SX_DateTime_Add(days, CS2SX_DT_New(2024, 1, 2, 0, 0, 0, 0));
    CS2SX_LINE(82);
    Nullable_DateTime none = ((Nullable_DateTime){0});
    CS2SX_LINE(83);
    Nullable_DateTime some = ((Nullable_DateTime){ CS2SX_DT_New(2024, 5, 6, 0, 0, 0, 0), 1 });
    CS2SX_LINE(84);
    List_CS2SX_TimeSpan* _list_42 = List_CS2SX_TimeSpan_New();
    List_CS2SX_TimeSpan_Add(_list_42, CS2SX_TimeSpan_FromSec(5));
    List_CS2SX_TimeSpan_Add(_list_42, CS2SX_TimeSpan_FromSec(1));
    List_CS2SX_TimeSpan* spans = _list_42;
    CS2SX_LINE(85);
    CS2SX_DateTime _minv_44 = (days->count > 0) ? List_CS2SX_DateTime_Get(days, 0) : 0;
    for (int _i_43 = 1; _i_43 < days->count; _i_43++)
      if (List_CS2SX_DateTime_Get(days, _i_43) < _minv_44) _minv_44 = List_CS2SX_DateTime_Get(days, _i_43);
    List_CS2SX_DateTime* _ord_45 = List_CS2SX_DateTime_New();
    for (int _i_46 = 0; _i_46 < days->count; _i_46++)
      List_CS2SX_DateTime_Add(_ord_45, List_CS2SX_DateTime_Get(days, _i_46));
    for (int _i_46 = 1; _i_46 < _ord_45->count; _i_46++)
    {
        CS2SX_DateTime _otmp_48 = _ord_45->data[_i_46];
        int _j_47 = _i_46 - 1;
        while (_j_47 >= 0 && (_lambda_3(_ord_45->data[_j_47]) != _lambda_3(_otmp_48) ? (_lambda_3(_ord_45->data[_j_47]) > _lambda_3(_otmp_48)) : 0))
          { _ord_45->data[_j_47+1] = _ord_45->data[_j_47]; _j_47--; }
        _ord_45->data[_j_47+1] = _otmp_48;
    }
    List_int* _sel_49 = List_int_New();
    for (int _i_50 = 0; _i_50 < _ord_45->count; _i_50++)
    {
        CS2SX_DateTime _e__sel_49 = List_CS2SX_DateTime_Get(_ord_45, _i_50);
        List_int_Add(_sel_49, (int)_lambda_4(_e__sel_49));
    }
    char* _sb12 = _cs2sx_next_buf();
    _sb12 = CS2SX_Format(_sb12, "10 %d %d %s %s %d %d %s %s", days->count, CS2SX_DT_Part((days->count > 0 ? _minv_44 : (CS2SX_ThrowNoElements(), _minv_44)), CS2SX_DT_DAY), CS2SX_BoolStr(List_CS2SX_DateTime_Contains(days, CS2SX_DT_New(2024, 1, 1, 0, 0, 0, 0))), CS2SX_BoolStr((none).has), CS2SX_DT_Part((some).value, CS2SX_DT_MONTH), CS2SX_DT_Part((((none).has ? (none).value : (CS2SX_DT_New(2000, 1, 1, 0, 0, 0, 0)))), CS2SX_DT_YEAR), CS2SX_BoolStr(List_CS2SX_TimeSpan_Contains(spans, CS2SX_TimeSpan_FromSec(1))), ({ __auto_type _jl = (_sel_49); int _jn = (_jl ? _jl->count : 0); CS2SX_JOIN_EACH(",", _jn, "%d", (int)(_jl->data[_ji])); }));
    const char* _ps_51 = _sb12;
    printf("%s\n", _ps_51 ? _ps_51 : "");
    CS2SX_LINE(88);
    CS2SX_Dir_Create("sdmc:/cs2sx_dirtest");
    CS2SX_LINE(89);
    for (int i = 0; i < 70; i++)
    {
        CS2SX_LINE(89);
        char* _sb13 = _cs2sx_next_buf();
        _sb13 = CS2SX_Format(_sb13, "sdmc:/cs2sx_dirtest/f%d%s", i, ((i % 2 == 0 ? ".nro" : ".txt")));
        CS2SX_File_WriteAllText(_sb13, "x");
    }
    CS2SX_LINE(90);
    char* _sb14 = _cs2sx_next_buf();
    _sb14 = CS2SX_Format(_sb14, "11 %d %d %d", CS2SX_ArrLen(CS2SX_StrArr_FromList(CS2SX_Dir_GetFiles("sdmc:/cs2sx_dirtest", "*"))), CS2SX_ArrLen(CS2SX_StrArr_FromList(CS2SX_Dir_GetFiles("sdmc:/cs2sx_dirtest", "*.NRO"))), CS2SX_ArrLen(CS2SX_StrArr_FromList(CS2SX_Dir_GetFiles("sdmc:/cs2sx_dirtest", "f1?.txt"))));
    const char* _ps_52 = _sb14;
    printf("%s\n", _ps_52 ? _ps_52 : "");
    CS2SX_LINE(91);
    __auto_type _fe_53 = CS2SX_StrArr_FromList(CS2SX_Dir_GetFiles("sdmc:/cs2sx_dirtest", "*"));
    for (int _i_f = 0; _i_f < (int)(CS2SX_ArrLen(_fe_53)); _i_f++)
    {
        const char* f = _fe_53[_i_f];
        CS2SX_File_Delete(f);
    }
    CS2SX_LINE(92);
    CS2SX_Dir_Delete("sdmc:/cs2sx_dirtest");
    CS2SX_LINE(93);
    printf("done\n");
}

void RecordsAndGapsApp_Free(RecordsAndGapsApp* self)
{
    if (!self) return;
    free(self);
}

Dog* CS2SX_With_Of_Dog(Dog* x, Func_Dog_Dog_t f)
{
    CS2SX_TRACE("CS2SX_With.Of_Dog", "Program.cs");
    CS2SX_LINE(102);
    return Func_Dog_Dog_Invoke(f, x);
}

Point* CS2SX_With_Of_Point(Point* x, Func_Point_Point_t f)
{
    CS2SX_TRACE("CS2SX_With.Of_Point", "Program.cs");
    CS2SX_LINE(105);
    return Func_Point_Point_Invoke(f, x);
}
