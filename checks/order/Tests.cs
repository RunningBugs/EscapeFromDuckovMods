using System;
using System.Collections.Generic;
using System.Linq;
using BetterSortingMod;
class Test {
    sealed class Stack { public int id; public double weight; public int units; }
    static void Assert(bool v,string msg){if(!v)throw new Exception(msg);}
    static void Main(){
        var rnd=new Random(552947);
        for(int test=0;test<10000;test++){
            int n=rnd.Next(0,100),capacity=rnd.Next(0,128);
            var locked=Enumerable.Range(0,capacity).Where(_=>rnd.Next(4)==0).ToList();
            var slots=Enumerable.Range(0,n).Select(i=>rnd.Next(4)==0?null:new Stack{id=i,weight=rnd.Next(0,12),units=rnd.Next(1,95)}).ToList();
            if(n>3 && slots[1]!=null && test%8==0) slots[1].weight=double.NaN;
            bool reverse=(test&1)==0;
            var before=slots.ToArray();
            var order=before.Where((_,i)=>i<capacity&&!locked.Contains(i)).OrderBy(x=>x==null).ThenBy(x=>x==null ||double.IsNaN(x.weight)?0:(reverse?-x.weight:x.weight)).ToList();
            int j=0;
            SlotOrdering.Apply(slots,capacity,locked,x=>x==null,x=>x.weight,reverse);
            for(int i=0;i<slots.Count;i++)
               Assert(ReferenceEquals(slots[i],i>=capacity||locked.Contains(i)?before[i]:order[j++]),"wrong slot: "+test);
            Assert(before.Sum(e=>e?.units??0)==slots.Sum(e=>e?.units??0),"unit count");
            Assert(!SlotOrdering.Apply(slots,capacity,locked,x=>x==null,x=>x.weight,reverse),"non-idempotent");
            var stable=slots.ToArray();
            try { SlotOrdering.Apply(slots,capacity,locked,x=>x==null,x=>throw new ApplicationException(),reverse); }
            catch(ApplicationException) {}
            Assert(slots.SequenceEqual(stable),"partial commit");
        }
        Console.WriteLine("PASS 10000 random inventories: locks, capacity, counts, stable ties, blanks, NaN, repeat sort and failed comparators");
    }
}
