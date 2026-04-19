using GenAI.Hub.AppServices.ConsensusService.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using GenAI.Hub.AppServices.Models.Response;

namespace GenAI.Hub.AppServices.ConsensusService
{
    public interface IConsensusService<T> where T : class, new()
    {
        ConsensusResult<T> Execute(List<FormResponse> responses);

    }
}
