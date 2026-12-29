/*
 * Date: 14.06.2015
 * Time: 05:18
 */


namespace IngDiBaSharesOrga.Langs
{
	/// <summary>
	/// Description of De.
	/// </summary>
	public class De : IStrings
	{
		public De()
		{
			ImportDepotCsvTitle = "Bitte Depot Auszug auswählen";
			ImportDepotCsvFileType = "Depot Auszug (*.csv)|*.csv";
			ImportDepotSummary = "Transaktionen total: {0}, davon neu: {1}, davon geändert {2}, davon doppelt: {3}, davon fehlerhaft: {4}";

		}

		public string ImportDepotCsvTitle { get; }
		public string ImportDepotCsvFileType { get; }

		public string ImportDepotPdfTitle { get; }
		public string ImportDepotPdfFileType { get; }

		public string ImportDepotSummary { get; }

	}
}
