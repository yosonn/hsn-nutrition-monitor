using Expo.HSN.Engine;

namespace Expo.HSN;

/// <summary>Isolated, short-lived records. Source amounts come from a finished ticket only.
/// An unauthenticated browser cannot supply labels, nutrients, measurements or another user's photo.</summary>
internal sealed partial class Jobs
{
    private sealed class Book(bool visitor)
    {
        public bool Visitor { get; } = visitor;
        public DateTimeOffset Expires { get; } = DateTimeOffset.UtcNow.AddMinutes(10);
        public List<ExpoReport.Entry> Rows { get; } = [];
    }

    private readonly Dictionary<(string Owner,string Visit),Book> books = new();
    internal const int MaxEntries = 8;

    internal void End(string owner,string visit)
    {
        lock(gate)
        {
            books.Remove((owner,visit));
            foreach(var item in tickets.Where(t=>t.Owner==owner&&t.Visit==visit).ToArray()) Forget(item);
        }
    }

    internal bool DeleteEntry(string owner,string visit,string id)
    {
        lock(gate)
        {
            Sweep();
            if(!books.TryGetValue((owner,visit),out var book)) return false;
            var deleted=book.Rows.RemoveAll(r=>r.Id==id)!=0;
            if(book.Rows.Count==0)books.Remove((owner,visit));
            return deleted;
        }
    }

    internal ExpoReport.Entry[] Diary(string owner,string visit)
    {
        lock(gate)
        {
            Sweep();
            return books.TryGetValue((owner,visit),out var book)?book.Rows.ToArray():[];
        }
    }

    internal ExpoResult? Original(string owner,string visit,string id)
    {
        lock(gate)
        {
            Sweep();
            var ticket=tickets.FirstOrDefault(t=>t.Owner==owner&&t.Visit==visit&&t.Id==id&&t.Status=="done");
            if(ticket?.Result!=null)return ticket.Adjusted??ticket.Result;
            return books.TryGetValue((owner,visit),out var book)?book.Rows.FirstOrDefault(r=>r.Id==id)?.Original:null;
        }
    }

    internal ExpoResult? Initial(string owner,string visit,string id)
    {
        lock(gate)
        {
            Sweep();
            return tickets.FirstOrDefault(t=>t.Owner==owner&&t.Visit==visit&&t.Id==id&&t.Status=="done")?.Result;
        }
    }

    internal int Revise(string owner,string visit,string id,ExpoResult old,ExpoResult? adjusted,string? invite)
    {
        lock(gate)
        {
            Sweep();
            var ticket=tickets.FirstOrDefault(t=>t.Owner==owner&&t.Visit==visit&&t.Id==id&&t.Status=="done");
            if(ticket?.Result==null)return 404;
            if(ticket.Visitor&&!Authorized(invite))return 403;
            if(!ReferenceEquals(ticket.Adjusted??ticket.Result,old)||
                (books.TryGetValue((owner,visit),out var book)&&book.Rows.Any(e=>e.Id==id))||
                tickets.Any(x=>x.Parent==ticket&&x.Pending))return 409;
            ticket.Adjusted=adjusted;
            return 200;
        }
    }

    internal int Store(string owner,string visit,ExpoReport.Entry entry, bool visitor,string? invite)
    {
        lock(gate)
        {
            Sweep();
            if(visitor&&!Authorized(invite))return 403;
            // Confirm ownership again after calculation, in case the operator or visitor cleared it.
            var current=Original(owner,visit,entry.Id);
            if(current==null || !ReferenceEquals(entry.Original,current))return 404;
            if(!books.TryGetValue((owner,visit),out var book))
            {
                if(books.Count>=256)return 429;
                books.Add((owner,visit),book=new(visitor));
            }
            var pos=book.Rows.FindIndex(r=>r.Id==entry.Id);
            if(pos<0 && book.Rows.Count>=MaxEntries)return 409;
            // The shared result contains neither a photo nor a pickup code. Strip the
            // one-time desktop transfer and stale profile fields from the diary as well.
            var saved=entry with {Original=current with {Original=null!,Summary="",Detail=null,ReportConflicts=null,Points=[],Alerts=[]}};
            if(pos<0)book.Rows.Add(saved);
            else book.Rows[pos]=saved;
            return 200;
        }
    }
}
