/*
 * Garmetix
 * Author: Amit Kumar
 * https://garmetix.com/
 * Copyright (c) 2026. All rights reserved.
 * Version: 6.0.0
 * License: https://garmetix.com/license
 * Website: https://garmetix.com/
*/
/*
 * Invoicing.cs
 * 
 * This file contains the definitions of classes related to invoicing in the Garmetix application.
 * It includes classes for Salesman, BaseInvoice, Customer, and Vendor.
 * These classes are designed to represent the various entities and their relationships within the invoicing system.
 * 
 * The classes are structured to support features such as tracking invoice details, calculating tax amounts, and managing customer and vendor information.
 * They also include properties for handling payment modes, GST system, and VAT system.
 * 
 * The use of attributes like [JsonIgnore] helps to control the serialization of certain properties when converting objects to JSON format.
 * This is particularly useful for properties that are calculated or derived from other properties, ensuring that only relevant data is included in API responses or data storage.
 *
 * 
 * Garmetix is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 * 
 * You should have received a copy of the GNU General Public License
 * along with Garmetix.  If not, see <http://www.gnu.org/licenses/>.
 */

using Garmetix.Core.Enums;
using Garmetix.Core.Models.Accounting;
using Garmetix.Core.Models.Base;
using Garmetix.Core.Models.Stores;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Garmetix.Core.Models.Inventory
{

    public abstract class BaseInvoice : CompanyBase
    {
        [Display(Name = "Invoice Number")] public required string InvoiceNumber { get; set; }
        [Display(Name = "Date")] public DateTime OnDate { get; set; }
        [Display(Name = "Return Invoice")] public bool ReturnInvoice { get; set; } = false;
        [Display(Name = "Invoice Type")] public InvoiceType InvoiceType { get; set; } = InvoiceType.Regular;
        [Display(Name = "Invoice Status")] public InvoiceStatus InvoiceStatus { get; set; } = InvoiceStatus.Pending;
        [Display(Name = "Original Invoice", AutoGenerateField = false)] public Guid? OriginalInvoiceId { get; set; }

        [Display(Name = "MRP")] public decimal MRP { get; set; }

        [Display(Name = "Base Price")] public decimal BasePrice { get; set; }
        [Display(Name = "Discount Amount")] public decimal DiscountAmount { get; set; }
        [Display(Name = "Tax Amount")] public decimal TaxAmount { get; set; }
        [Display(Name = "Net Amount/Sub Total")] public decimal NetAmount { get; set; }
        [Display(Name = "Round Off")] public decimal RoundOff { get; set; } = 0;
        [Display(Name = "Bill Amount")] public decimal BillAmount { get; set; }

        [Display(Name = "Quantity")] public decimal Quantity { get; set; }
        [Display(Name = "Item Count")] public int ItemCount { get; set; }
        [Display(Name = "Payment Mode")] public PaymentMode? PaymentMode { get; set; }

        //Handling GST System and Vat System as well

        [Display(Name = "CGST Amount")] public decimal? CGSTAmount { get; set; }
        [Display(Name = "SGST Amount")] public decimal? SGSTAmount { get; set; }
        [Display(Name = "IGST Amount")] public decimal? IGSTAmount { get; set; }
        [Display(Name = "Inter State")] public bool InterState { get; set; } = false;

    }


    public class Customer : CompanyBase
    {
        [Display(Name = "Name")] public required string Name { get; set; }
        [Display(Name = "Address")] public string Address { get; set; } = "Dumka";
        [Display(Name = "City")] public string City { get; set; } = "Dumka";
        [Display(Name = "Zip Code")] public string ZipCode { get; set; } = "814101";
        [Display(Name = "State")] public string? State { get; set; } = "Jharkhand";
        [Display(Name = "Country")] public string Country { get; set; } = "India";
        [Display(Name = "Mobile Number")] public required string MobileNumber { get; set; }
        [Display(Name = "Email")] public string? Email { get; set; }

        [Display(Name = "Birth Date")] public DateTime? BirthDate { get; set; }
        [Display(Name = "Anniversary")] public DateTime? Aniversary { get; set; }
        [Display(Name = "Party ID")] public Guid? PartyId { get; set; }
        [Display(Name = "Registered")] public bool Registred { get; set; } = false;
        [Display(Name = "GSTIN")] public string? GSTIN { get; set; }
        [Display(Name = "GST Legal Name")] public string? GSTLegalName { get; set; }
        [Display(Name = "GST Trade Name")] public string? GSTTradeName { get; set; }
        [Display(Name = "GST Principal Address")] public string? GSTPrincipalAddress { get; set; }
        [Display(Name = "GST State Code")] public string? GSTStateCode { get; set; }
        [Display(Name = "GST Taxpayer Type")] public string? GSTTaxpayerType { get; set; }
        [Display(Name = "GST Registration Status")] public string? GSTRegistrationStatus { get; set; }
        [Display(Name = "GST Verified")] public bool GSTVerified { get; set; } = false;
        [Display(Name = "GST Verified At")] public DateTime? GSTVerifiedAt { get; set; }
        [Display(Name = "GST Lookup Source")] public string? GSTLookupSource { get; set; }
        [Display(Name = "GST Mismatch Alert")] public string? GSTMismatchAlert { get; set; }
        [Display(Name = "Amount")] public decimal Amount { get; set; } = 0;
        [Display(Name = "Bill Count")] public int BillCount { get; set; } = 0;
        // The current total available credit
        [Display(Name = "Store Credit Balance")] public decimal CreditBalance { get; set; } = 0;
        public decimal LoyaltyPoints { get; set; } = 0;
        [Display(Name = "Customer Party", AutoGenerateField = false)] public virtual Party? Party { get; set; }
    }
    // The audit trail for every credit added or spent

    /// <summary>
    /// Store Customer Advance Payment and Sale Return Amount 
    /// Can Later be used for Customer Loyalty Program and Credit Limit Management
    /// </summary>
    public class StoreCreditLedger
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid CustomerId { get; set; }
        public DateTime TransactionDate { get; set; } = DateTime.Now;

        // Positive amount when a return happens. Negative amount when spent.
        public decimal Amount { get; set; } = 0;

        // Explanation: e.g., "Credit for Return RET-INV-001"
        public string Description { get; set; } = string.Empty;

        public virtual Customer? Customer { get; set; }
    }
    public class Vendor : CompanyBase
    {
        [Display(Name = "Name")] public required string Name { get; set; }
        [Display(Name = "Address")] public required string Address { get; set; }
        [Display(Name = "City")] public required string City { get; set; }
        [Display(Name = "Zip Code")] public string? ZipCode { get; set; }
        [Display(Name = "Mobile Number")] public required string MobileNumber { get; set; }
        [Display(Name = "Email")] public string? Email { get; set; }
        [Display(Name = "Start Date")] public DateTime StartDate { get; set; } = DateTime.Now;
        [Display(Name = "End Date")] public DateTime? EndDate { get; set; } = null;

        [Display(Name = "GSTIN")] public string? GSTIN { get; set; }
        [Display(Name = "GST Legal Name")] public string? GSTLegalName { get; set; }
        [Display(Name = "GST Trade Name")] public string? GSTTradeName { get; set; }
        [Display(Name = "GST Principal Address")] public string? GSTPrincipalAddress { get; set; }
        [Display(Name = "GST State Code")] public string? GSTStateCode { get; set; }
        [Display(Name = "GST Taxpayer Type")] public string? GSTTaxpayerType { get; set; }
        [Display(Name = "GST Registration Status")] public string? GSTRegistrationStatus { get; set; }
        [Display(Name = "GST Verified")] public bool GSTVerified { get; set; } = false;
        [Display(Name = "GST Verified At")] public DateTime? GSTVerifiedAt { get; set; }
        [Display(Name = "GST Lookup Source")] public string? GSTLookupSource { get; set; }
        [Display(Name = "GST Mismatch Alert")] public string? GSTMismatchAlert { get; set; }
        [Display(Name = "PAN")] public string? Pan { get; set; }
        [Display(Name = "TAN")] public string? Tan { get; set; }
        [Display(Name = "Active")] public bool Active { get; set; }
        [Display(Name = "Party", AutoGenerateField = false)] public Guid? PartyId { get; set; }
        [Display(Name = "Vendor Type")] public VendorType? VendorType { get; set; }

        [Display(Name = "Party", AutoGenerateField = false)] public virtual Party? Party { get; set; }
        [Display(Name = "Bill Count")] public int BillCount { get; set; } = 0;
        [Display(Name = "Bill Amount")] public decimal BillAmount { get; set; } = 0;
        [Display(Name = "Paid Amount")] public decimal Paid { get; set; } = 0;
        [Display(Name = "Balance Amount")]
        [JsonIgnore]
        public decimal Balance
        { get { return Math.Round(BillAmount - Paid, 0); } }
    }


    public class PurchaseInvoice : BaseInvoice
    {
        [Display(Name = "Vendor", AutoGenerateField = false)] public Guid VendorId { get; set; }
        [Display(Name = "Vendor Name")] public string? VendorName { get; set; }
        [Display(Name = "Vendor GSTIN")] public string? VendorGSTIN { get; set; }
        [Display(Name = "Inward Number")] public required string InwardNumber { get; set; }
        [Display(Name = "Inward Date")] public DateTime InwardDate { get; set; } = DateTime.Now.AddDays(-1);
        [Display(Name = "Fright Amount")] public decimal FrightAmount { get; set; } = 0;
        [Display(Name = "Supplier Invoice Date")] public DateTime? SupplierInvoiceDate { get; set; }
        [Display(Name = "Store Group", AutoGenerateField = false)] public Guid? StoreGroupId { get; set; }
        [Display(Name = "Store", AutoGenerateField = false)] public Guid? StoreId { get; set; }
        [Display(Name = "Vendor", AutoGenerateField = false)] public virtual Vendor? Vendor { get; set; }
        [Display(Name = "Due Date")] public DateTime DueDate { get; set; } = DateTime.Today.AddDays(45);
    }

    public class Invoice : BaseInvoice
    {
        [Display(Name = "Customer", AutoGenerateField = false)] public Guid CustomerId { get; set; }
        [Display(Name = "Salesman", AutoGenerateField = false)] public Guid SalemanId { get; set; }

        [Display(Name = "Customer Name")] public string? CustomerName { get; set; }
        [Display(Name = "Customer Mobile Number")] public string CustomerMobileNumber { get; set; } = string.Empty;
        [Display(Name = "Customer GSTIN")] public string? CustomerGSTIN { get; set; }

        [Display(Name = "Credit Sale")] public bool CreditSale { get; set; }
        [Display(Name = "B2B Sale")] public bool B2BSale { get; set; } = false;
        [Display(Name = "Sale Invoice Type")] public SaleInvoiceType SaleInvoiceType { get; set; } = SaleInvoiceType.B2C;

        [Display(Name = "Bill Discount", AutoGenerateField = false)] public decimal BillDiscountAmount { get; set; } = 0m;
        [Display(Name = "Remarks")] public string? Remarks { get; set; }

        /// <summary>
        /// The GST filing period this invoice belongs to. Auto-set to <see cref="BaseInvoice.OnDate"/> at
        /// creation (see GarmetixDbContext.StampInvoiceBookDates) and can only be changed afterward from the
        /// dedicated "Invoice Books Adjustment" page - never from the sale invoice entry form itself. GST
        /// Returns (GSTR-1/3B/HSN summary/invoice register) filter and date Sale invoices by BookDate, not
        /// OnDate; payments, accounting postings and every other module keep using OnDate unchanged.
        /// </summary>
        [Display(Name = "Book Date")] public DateTime BookDate { get; set; }
        [Display(Name = "Book Date Updated At", AutoGenerateField = false)] public DateTime? BookDateUpdatedAt { get; set; }
        [Display(Name = "Book Date Updated By", AutoGenerateField = false)] public string? BookDateUpdatedBy { get; set; }

        [Display(Name = "Salesman", AutoGenerateField = false)] public virtual Salesman? Saleman { get; set; }
        [Display(Name = "Customer", AutoGenerateField = false)] public virtual Customer? Customer { get; set; }
        [Display(Name = "Invoice Items", AutoGenerateField = false)] public virtual ICollection<InvoiceItem> InvoiceItems { get; set; } = new List<InvoiceItem>();
        [Display(Name = "Invoice Payments", AutoGenerateField = false)] public virtual ICollection<InvoicePayment>? Payments { get; set; } = new List<InvoicePayment>();
        [Display(Name = "Card Payment", AutoGenerateField = false)] public virtual ICollection<CardPayment>? CardPayments { get; set; } = null;

        [Display(Name = "Paid Amount", AutoGenerateField = false)]
        public decimal PaidAmount { get; set; }
        [Display(Name = "Balance Amount", AutoGenerateField = false)]
        [JsonIgnore]
        public decimal BalanceAmount => BillAmount - PaidAmount;

        [Display(AutoGenerateField = false)]
        [JsonIgnore]
        public bool IsAmountDue { get { return BalanceAmount > 0; } }


        [Display(Name = "Store", AutoGenerateField = false)]
        public Guid StoreId { get; set; }
        public virtual Store? Store { get; set; }
    }

    public class InvoicePayment : CompanyBase
    {
        [Display(Name = "Invoice", AutoGenerateField = false)] public Guid InvoiceId { get; set; }
        [Display(Name = "Date")] public DateTime OnDate { get; set; }
        [Display(Name = "Amount")] public decimal Amount { get; set; }
        [Display(Name = "Reference Number")] public string? ReferenceNumber { get; set; }

        [Display(Name = "Payment Mode")] public PaymentMode PaymentMode { get; set; }
        [Display(Name = "Store", AutoGenerateField = false)] public Guid StoreId { get; set; }
        [Display(Name = "Bank Account", AutoGenerateField = false)] public Guid? BankAccountId { get; set; }
        [Display(Name = "Adjustment Source Type")] public string? AdjustmentSourceType { get; set; }
        [Display(Name = "Adjustment Source", AutoGenerateField = false)] public Guid? AdjustmentSourceId { get; set; }
        [Display(Name = "Gateway Reference")] public string? GatewayReference { get; set; }
        [Display(Name = "Settlement Status")] public string? SettlementStatus { get; set; }
        [Display(Name = "Payment Details Json")] public string? PaymentDetailsJson { get; set; }
        /// <summary>
        /// Set once this payment (a Card/UPI receipt against a POS/EDC Machine account) has been
        /// included in an <see cref="Garmetix.Core.Models.Accounting.EdcSettlementBatch"/> reconciling
        /// it against the actual bank credit. Null/unset means still outstanding.
        /// </summary>
        [Display(Name = "EDC Settlement Batch", AutoGenerateField = false)] public Guid? EdcSettlementBatchId { get; set; }
    }

    public class CardPayment : CompanyBase
    {
        [Display(Name = "Invoice", AutoGenerateField = false)] public Guid InvoiceId { get; set; }
        [Display(Name = "Amount")] public decimal Amount { get; set; }
        [Display(Name = "Date")] public DateTime OnDate { get; set; }
        [Display(Name = "Auth Code")] public int AuthCode { get; set; }
        [Display(Name = "Card Number")] public int CardNumber { get; set; }
        [Display(Name = "Card")] public Card Card { get; set; } = Card.DebitCard;
        [Display(Name = "Card Type")] public CardType CardType { get; set; } = CardType.Rupay;

        [Display(Name = "Bank Name")] public string? BankName { get; set; }
        [Display(Name = "Store", AutoGenerateField = false)] public Guid StoreId { get; set; }
        [Display(Name = "Bank Account", AutoGenerateField = false)] public Guid? BankAccountId { get; set; }
        [Display(Name = "Masked Card Number")] public string? MaskedCardNumber { get; set; }
        [Display(Name = "Approval Code")] public string? ApprovalCode { get; set; }
        [Display(Name = "Gateway Reference")] public string? GatewayReference { get; set; }
        [Display(Name = "Settlement Reference")] public string? SettlementReference { get; set; }
    }

    public class VendorPayment : CompanyBase
    {
        [Display(Name = "Vendor", AutoGenerateField = false)] public Guid VendorId { get; set; }
        [Display(Name = "Amount")] public decimal Amount { get; set; }
        [Display(Name = "UTR Number")] public string? UTRNumber { get; set; }
        [Display(Name = "Cheque Number")] public string? ChequeNumber { get; set; }
        [Display(Name = "Date")] public DateTime OnDate { get; set; }
        // Legacy column that predates PurchaseInvoiceId. It is not a sales invoice reference, so it deliberately
        // has no navigation to Invoice: that would make EF add a foreign key to SalesInvoices.
        [Display(Name = "Invoice", AutoGenerateField = false)] public Guid InvoiceId { get; set; }
        [Display(Name = "Purchase Invoice", AutoGenerateField = false)] public Guid? PurchaseInvoiceId { get; set; }
        [Display(Name = "Payment Mode")] public PaymentMode PaymentMode { get; set; } = PaymentMode.Cash;
        [Display(Name = "Bank Account", AutoGenerateField = false)] public Guid? BankAccountId { get; set; }
        [Display(Name = "Reference Number")] public string? ReferenceNumber { get; set; }
        [Display(Name = "Purchase Invoice", AutoGenerateField = false)] public virtual PurchaseInvoice? PurchaseInvoice { get; set; }
        [Display(Name = "Vendor", AutoGenerateField = false)] public virtual Vendor? Vendor { get; set; }
    }

    public class PurchasePayment : StoreBase
    {
        [Display(Name = "Purchase Invoice", AutoGenerateField = false)] public Guid PurchaseInvoiceId { get; set; }
        [Display(Name = "Vendor", AutoGenerateField = false)] public Guid VendorId { get; set; }
        [Display(Name = "Date")] public DateTime OnDate { get; set; } = DateTime.Now;
        [Display(Name = "Amount")] public decimal Amount { get; set; }
        [Display(Name = "Payment Mode")] public PaymentMode PaymentMode { get; set; } = PaymentMode.Cash;
        [Display(Name = "Bank Account", AutoGenerateField = false)] public Guid? BankAccountId { get; set; }
        [Display(Name = "Reference Number")] public string? ReferenceNumber { get; set; }
        [Display(Name = "Voucher", AutoGenerateField = false)] public Guid? VoucherId { get; set; }
        [Display(Name = "Adjustment Source Type")] public string? AdjustmentSourceType { get; set; }
        [Display(Name = "Adjustment Source", AutoGenerateField = false)] public Guid? AdjustmentSourceId { get; set; }
        [Display(Name = "Remarks")] public string? Remarks { get; set; }
        public virtual PurchaseInvoice? PurchaseInvoice { get; set; }
        public virtual Vendor? Vendor { get; set; }
    }

    //TODO: need to make it robust so no need to store in db which can be calculated
    //TODO: add JsonIgnore attribute for those properties
    public class InvoiceItem : CompanyBase
    {
        [Display(Name = "Invoice", AutoGenerateField = false)] public Guid InvoiceId { get; set; }
        [Display(Name = "Product", AutoGenerateField = false)] public Guid ProductId { get; set; }
        [Display(Name = "Barcode")] public required string Barcode { get; set; }
        [Display(Name = "Product Name Snapshot")] public string? ProductName { get; set; }
        [Display(Name = "HSN Code Snapshot")] public string? HSNCode { get; set; }
        [Display(Name = "Unit Snapshot")] public Unit? Unit { get; set; }
        [Display(Name = "Product Category Snapshot", AutoGenerateField = false)] public Guid? ProductCategoryId { get; set; }
        [Display(Name = "Product Sub Category Snapshot", AutoGenerateField = false)] public Guid? ProductSubCategoryId { get; set; }

        [Display(Name = "MRP")] public decimal MRP { get; set; }
        [Display(Name = "Discount Amount")] public decimal DiscountAmount { get; set; }
        [Display(Name = "Base Price")] public decimal BasePrice { get; set; }
        [Display(Name = "Tax Percentage")] public decimal TaxPercentage { get; set; }
        [Display(Name = "Tax Amount")] public decimal TaxAmount { get; set; }
        [Display(Name = "CGST Amount")] public decimal? CGSTAmount { get; set; }
        [Display(Name = "SGST Amount")] public decimal? SGSTAmount { get; set; }
        [Display(Name = "IGST Amount")] public decimal? IGSTAmount { get; set; }
        [Display(Name = "Amount")] public decimal Amount { get; set; }

        [Display(Name = "Tax Type")] public TaxType TaxType { get; set; }
        [Display(Name = "Tax", AutoGenerateField = false)] public Guid TaxId { get; set; }
        [Display(Name = "Tax", AutoGenerateField = false)] public virtual Tax? Tax { get; set; }
        [Display(Name = "Billed Quantity")] public decimal BilledQuantity { get; set; }
        //[Display(Name = "Actual Quantity")] public decimal ActualQuantity { get; set; }

        [JsonIgnore]
        [Display(Name = "Product", AutoGenerateField = false)] public virtual Product? Product { get; set; }
        [JsonIgnore]
        [Display(Name = "Invoice", AutoGenerateField = false)] public virtual Invoice? Invoice { get; set; }

        [JsonIgnore]
        [Display(Name = "Taxable Amount")] public decimal TaxableAmount { get { return Math.Round((MRP - DiscountAmount) / (1 + (TaxPercentage / 100)), 2); } }
        [JsonIgnore]
        [Display(Name = "Total Tax Amount")] public decimal TotalTaxAmount { get { return Math.Round(TaxableAmount * (TaxPercentage / 100), 2); } }

        [JsonIgnore]
        [Display(Name = "Line Total")] public decimal LineTotal { get { return Math.Round(TaxableAmount + TotalTaxAmount, 2); } }

        [JsonIgnore]
        public virtual ProductType Category { get; set; } = ProductType.Apparels;
    }

    public class PurchaseInvoiceItem : InvoiceItem
    {

        [Display(Name = "Invoice", AutoGenerateField = false)] public virtual new PurchaseInvoice? Invoice { get; set; }
    }
}
