using Microsoft.AspNetCore.Mvc;

namespace idempotency.Controllers
{
    [ApiController]
    [Route("[controller]")]
    public class InvoicesController : ControllerBase
    {
        public List<Invoice> Invoices = new List<Invoice>
        {

        };

        private readonly ILogger<InvoicesController> _logger;

        public InvoicesController(ILogger<InvoicesController> logger)
        {
            _logger = logger;
        }

        [HttpPost]
        [idempotency]
        public IActionResult CreateInvoice([FromBody] Invoice invoice)
        {
            Task.Delay(500).Wait(); // Simulate a long-running operation
            invoice.Id = Guid.NewGuid();
            Invoices.Add(invoice);
            return CreatedAtAction(nameof(Get), new { id = invoice.Id }, invoice);
        }

        [HttpGet()]
        public IActionResult Get(Guid Id)
        {
            var invoice = Invoices.FirstOrDefault(i => i.Id == Id);
            if (invoice == null)
            {
                return NotFound();
            }
            return Ok(invoice);
        }
    }
}
