using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using GenAI.Hub.AppServices.Attributes;

namespace GenAI.Hub.AppServices.ConsensusService.Models
{
    public class ValveDimension
    {
        [SourceField("size_inch")]
        public string Size_inch { get; set; }
        [SourceField("size_mm")]
        public int Size_Mm { get; set; }
        [SourceField("L")]
        public decimal L { get; set; }
        [SourceField("tag_no")]
        public string TagNo { get; set; }
        [SourceField("item")]
        public string Item { get; set; }
    }
}
