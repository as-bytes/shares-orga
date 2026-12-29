/*
 * Created by SharpDevelop.
 * User: JustMe
 * Date: 06/10/2015
 * Time: 20:15
 * 
 * To change this template use Tools | Options | Coding | Edit Standard Headers.
 */
using System;

namespace IngDiBaSharesOrga.Langs
{
	/// <summary>
	/// Description of De.
	/// </summary>
	public class En : IStrings
	{
		public En()
		{
			ImportDepotCsvTitle = "Please select depot statement";
			ImportDepotCsvFileType = "depot statement (*.csv)|*.csv";

			ImportDepotPdfTitle = "Please select depot statement";
			ImportDepotPdfFileType = "depot statement (*.pdf)|*.pdf";
			ImportDepotSummary = "orders total: {0}, new: {1}, modified: {2}, dupes: {3}, errorneous: {4}";
		}

		public string ImportDepotCsvTitle { get; }
		public string ImportDepotCsvFileType { get; }
		public string ImportDepotPdfTitle { get; }
		public string ImportDepotPdfFileType { get; }
		public string ImportDepotSummary { get; }
	}
}
