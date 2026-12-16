using System;
using System.Linq;
using System.Collections.Generic;
namespace Axisore.RadRecord {
 // Derived, disposable in-memory order index. Record revisions remain the authority.
 public sealed class RecordOrderIndex {
  long version=-1;string sort;bool descending;List<Record> rows=new List<Record>();
  public IList<Record> Sorted(Store store,string key,bool desc,Func<Record,string> value){
   if(version==store.Generation&&sort==key&&descending==desc)return rows;
   IEnumerable<Record> active=store.Current.Values.Where(r=>!r.Retired);
   IOrderedEnumerable<Record> ordered=desc?active.OrderByDescending(value,StringComparer.CurrentCultureIgnoreCase):active.OrderBy(value,StringComparer.CurrentCultureIgnoreCase);
   rows=ordered.ThenByDescending(r=>store.Created(r)).ThenBy(r=>r.Id,StringComparer.Ordinal).ToList();version=store.Generation;sort=key;descending=desc;return rows;
  }
 }
}
