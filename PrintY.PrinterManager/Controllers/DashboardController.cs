using AutoMapper;
using Microsoft.AspNetCore.Mvc;
using PrintY.PrinterManager.Models.DTOs;
using PrintY.PrinterManager.Models.Entities;

namespace PrintY.PrinterManager.Controllers
{
    public class DashboardController : ApiControllerBase
    {
        private readonly IMapper _mapper;
        public DashboardController(IMapper mapper)
        {
            _mapper = mapper;
        }

        [HttpGet]
        [Route("test")]
        public IActionResult Test()
        {
            var p = new Printer()
            {
                Name = "Test",
                Manufacturer = "Test",
                Model = "Test",
                SerialNumber = "Test"
            };
            var dto = new PrinterDTO();
            _mapper.Map(p, dto);  

            return View();
        }
    }
}
