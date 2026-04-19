using GenAI.Hub.Abstractions.Models.Responses;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using GenAI.Hub.AppServices.Models.Response;

namespace GenAI.Hub.AppServices.TableRecognizer
{
    public interface ITableRecognizerService
    {
        List<FormResponse> ParseAsync(List<GenAiResponse> aiResponse);
    }
}
