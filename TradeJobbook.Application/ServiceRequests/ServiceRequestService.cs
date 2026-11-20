using Microsoft.Extensions.Logging;
using TradeJobbook.Application.Common;
using TradeJobbook.Application.Customers;
using TradeJobbook.Application.Properties;
using TradeJobbook.Application.Trades;
using TradeJobbook.Domain.Customers;
using TradeJobbook.Domain.Properties;
using TradeJobbook.Domain.ServiceRequests;
using TradeJobbook.Domain.Trades;

namespace TradeJobbook.Application.ServiceRequests;

/// <summary>
/// Scenario 1: an administrator records a service request received by phone or email.
/// Business rules live in the ServiceRequest entity; invalid input surfaces as a DomainException.
/// </summary>
public sealed class ServiceRequestService
{
    private readonly ICustomerRepository _customerRepository;
    private readonly IPropertyRepository _propertyRepository;
    private readonly ITradeCatalogRepository _tradeCatalogRepository;
    private readonly IServiceRequestRepository _serviceRequestRepository;
    private readonly IServiceRequestNumberGenerator _numberGenerator;
    private readonly IFileStorage _fileStorage;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ServiceRequestService> _logger;

    public ServiceRequestService(
        ICustomerRepository customerRepository,
        IPropertyRepository propertyRepository,
        ITradeCatalogRepository tradeCatalogRepository,
        IServiceRequestRepository serviceRequestRepository,
        IServiceRequestNumberGenerator numberGenerator,
        IFileStorage fileStorage,
        TimeProvider timeProvider,
        ILogger<ServiceRequestService> logger)
    {
        _customerRepository = customerRepository;
        _propertyRepository = propertyRepository;
        _tradeCatalogRepository = tradeCatalogRepository;
        _serviceRequestRepository = serviceRequestRepository;
        _numberGenerator = numberGenerator;
        _fileStorage = fileStorage;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <exception cref="NotFoundException">The customer, property, trade type, or category does not exist.</exception>
    public async Task<ServiceRequestResult> CreateAsync(CreateServiceRequestCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        var customer = await _customerRepository.GetByIdAsync(command.CustomerId, ct)
            ?? throw new NotFoundException(nameof(Customer), command.CustomerId);

        var property = await _propertyRepository.GetByIdAsync(command.PropertyId, ct)
            ?? throw new NotFoundException(nameof(Property), command.PropertyId);

        var tradeType = await _tradeCatalogRepository.GetTradeTypeByIdAsync(command.TradeTypeId, ct)
            ?? throw new NotFoundException(nameof(TradeType), command.TradeTypeId);

        var serviceCategory = await _tradeCatalogRepository.GetServiceCategoryByIdAsync(command.ServiceCategoryId, ct)
            ?? throw new NotFoundException(nameof(ServiceCategory), command.ServiceCategoryId);

        var referenceNumber = await _numberGenerator.NextAsync(ct);
        var utcNow = _timeProvider.GetUtcNow().UtcDateTime;

        // Validates the request before any files are written.
        var serviceRequest = ServiceRequest.Create(
            referenceNumber,
            customer,
            property,
            tradeType,
            serviceCategory,
            command.Title,
            command.Description,
            command.Priority,
            command.Source,
            command.PreferredServiceDate,
            utcNow);

        var savedPaths = new List<string>();

        try
        {
            foreach (var attachment in command.Attachments ?? [])
            {
                var storagePath = await _fileStorage.SaveAsync(
                    attachment.Content, attachment.FileName, attachment.ContentType, ct);

                savedPaths.Add(storagePath);

                // The Domain checks file type, size, and the per-request photo limit.
                serviceRequest.AddAttachment(
                    attachment.FileName, storagePath, attachment.ContentType, attachment.FileSizeBytes, utcNow);
            }

            await _serviceRequestRepository.AddAsync(serviceRequest, ct);
        }
        catch
        {
            await DeleteSavedFilesAsync(savedPaths);
            throw;
        }

        return ServiceRequestResult.From(serviceRequest);
    }

    /// <summary>
    /// Best-effort cleanup of files saved before a failure. Runs even if the original operation was cancelled,
    /// and never replaces the original error.
    /// </summary>
    private async Task DeleteSavedFilesAsync(IEnumerable<string> storagePaths)
    {
        foreach (var storagePath in storagePaths)
        {
            try
            {
                await _fileStorage.DeleteAsync(storagePath, CancellationToken.None);
            }
            catch (Exception ex)
            {
                // Log and continue so the remaining files are still attempted and the original error is rethrown.
                _logger.LogWarning(
                    ex,
                    "Failed to delete stored file {StoragePath} while cleaning up after a failed service request.",
                    storagePath);
            }
        }
    }
}
