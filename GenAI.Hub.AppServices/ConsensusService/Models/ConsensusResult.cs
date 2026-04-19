using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GenAI.Hub.AppServices.ConsensusService.Models
{
    public class ConsensusResult<T>
    {
        public List<T> Data { get; set; } = new();
        public List<RowComparisonResult> FullReport { get; set; } = new();
    }
}
