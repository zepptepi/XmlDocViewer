using System.Text;
using XmlDocViewer.Core.Model;
using XmlDocViewer.Core.Xml;

namespace XmlDocViewer.Core.Formats;

/// <summary>Печатная форма счёта-фактуры / УПД (форматы 997_01, версии 5.01, 5.02, 5.03).</summary>
public sealed class UpdFormat : IDocumentFormat, IVersionedStructureCheck
{
    public string Id => "upd-997-01";
    public string DisplayName => "Счёт-фактура / Универсальный передаточный документ (УПД)";
    public IReadOnlyList<string> SupportedVersions { get; } = new[] { "5.01", "5.02", "5.03" };

    public bool CanHandle(DocumentIdentity id)
    {
        if (id.RootKey == "Файл")
        {
            if (id.Knd != null && id.Knd != "1115131") return false;
            var doc = id.Document;
            if (doc == null) return false;
            if (doc.Child("СвСчФакт") != null || doc.Child("ТаблСчФакт") != null || doc.Child("СвПродПер") != null) return true;
            // Функции СвРК/СвЗК без основной таблицы: документ всё равно относится к формату 997_01.
            return id.Knd == "1115131" && id.Version != null && (id.Version == "5.01" || id.Version == "5.02" || id.Version == "5.03");
        }
        if (id.RootKey == "Документ/СвСчФакт") return true;
        return false;
    }

    public bool StructureMatches(DocumentIdentity id)
    {
        var doc = id.Document;
        if (id.RootKey == "Документ/СвСчФакт") return id.Root.Child("СвСчФакт") != null;
        if (doc == null) return false;
        return doc.Child("СвСчФакт") != null;
    }

    public PrintForm Build(FormatContext c)
    {
        var form = c.Form;
        var root = c.Root;

        // Упрощённая структура: <Документ><СвСчФакт>…</СвСчФакт></Документ>.
        if (root.Name == "Документ")
        {
            return BuildSimplified(c);
        }

        var doc = H.Kid(c, root, "Документ") ?? throw new FormatException("В файле отсутствует элемент «Документ».");
        string? version = root.Attr("ВерсФорм")?.Trim();

        // Атрибуты файла обмена.
        var fileReq = Blocks.Req("Файл обмена", boxed: true, fontSize: 8.5, labelWidth: 0.30);
        Blocks.RN(fileReq, "Идентификатор файла (ИдФайл)", H.AN(c, root, "ИдФайл"));
        Blocks.RN(fileReq, "Версия формата (ВерсФорм)", H.AN(c, root, "ВерсФорм"));
        Blocks.RN(fileReq, "Версия программы (ВерсПрог)", H.AN(c, root, "ВерсПрог"));

        var svUch = H.Kid(c, root, "СвУчДокОбор");
        if (svUch != null)
        {
            Blocks.RN(fileReq, "ИдОтпр", H.AN(c, svUch, "ИдОтпр"));
            Blocks.RN(fileReq, "ИдПол", H.AN(c, svUch, "ИдПол"));
            var oe = H.Kid(c, svUch, "СвОЭДОтпр");
            if (oe != null)
            {
                var parts = Common.NonEmpty(H.AN(c, oe, "НаимОрг"), H.AN(c, oe, "ИННЮЛ") is { } inn ? "ИНН " + inn : null, H.AN(c, oe, "ИдЭДО") is { } eid ? "ИдЭДО " + eid : null);
                Blocks.RN(fileReq, "Оператор ЭДО", parts);
            }
        }

        // Атрибуты документа.
        var knd = H.AN(c, doc, "КНД");
        var func = H.AN(c, doc, "Функция");
        var poFact = H.AN(c, doc, "ПоФактХЖ");
        var naimDokOpr = H.AN(c, doc, "НаимДокОпр");
        var dateInf = H.AN(c, doc, "ДатаИнфПр");
        var vremInf = H.AN(c, doc, "ВремИнфПр");
        var naimekSub = H.AN(c, doc, "НаимЭконСубСост");
        var osnDover = H.AN(c, doc, "ОснДоверОргСост");
        var soglsStr = H.AN(c, doc, "СоглСтрДопИнф");
        var uid = H.AN(c, doc, "УИД");

        var svSch = H.Kid(c, doc, "СвСчФакт") ?? throw new FormatException("В документе отсутствует элемент «СвСчФакт».");
        var is501 = svSch.HasChild("НомерСчФ") || svSch.HasChild("ИспрСчФ") || svSch.HasChild("ДокПодтвОтгр") || svSch.HasChild("ДопСвФХЖ1") && svSch.Child("ДопСвФХЖ1")!.HasAttr("НаимОКВ");
        if (version == null) version = is501 ? "5.01" : "5.02";

        var isKschfLike = func is "СЧФ" or "СЧФДОП" or "ДОП" or "СвРК" or "СвЗК";

        // --- Заголовок и реквизиты шапки ---
        string? nomDoc, dateDoc, nomIspr = null, dateIspr = null, kodOkv = null, naimOkv = null, kursVal = null;
        string? imyaP = null, imyaPo = null;
        if (is501)
        {
            nomDoc = H.AN(c, svSch, "НомерСчФ");
            dateDoc = H.AN(c, svSch, "ДатаСчФ");
            kodOkv = H.AN(c, svSch, "КодОКВ");
            var isp = H.Kid(c, svSch, "ИспрСчФ");
            if (isp != null)
            {
                nomIspr = H.AN(c, isp, "НомИспрСчФ") ?? H.AN(c, isp, "ДефНомИспрСчФ");
                dateIspr = H.AN(c, isp, "ДатаИспрСчФ") ?? H.AN(c, isp, "ДефДатаИспрСчФ");
            }
        }
        else
        {
            nomDoc = H.AN(c, svSch, "НомерДок");
            dateDoc = H.AN(c, svSch, "ДатаДок");
            imyaP = H.AN(c, svSch, "ИмяФайлИспрПрод");
            imyaPo = H.AN(c, svSch, "ИмяФайлИспрПок");
            var isp = H.Kid(c, svSch, "ИспрДок");
            if (isp != null)
            {
                nomIspr = H.AN(c, isp, "НомИспр");
                dateIspr = H.AN(c, isp, "ДатаИспр");
            }
        }

        // Тип документа по функции.
        string typeDoc;
        string? statusText;
        switch (func)
        {
            case "СЧФ": typeDoc = "Счёт-фактура"; statusText = "1 — счёт-фактура"; break;
            case "СЧФДОП": typeDoc = "Счёт-фактура и передаточный документ (акт) — УПД"; statusText = "1 — счёт-фактура и передаточный документ (акт)"; break;
            case "ДОП": typeDoc = "Передаточный документ (акт) — УПД"; statusText = "2 — передаточный документ (акт)"; break;
            case "СвРК": typeDoc = "Уведомление о получении (принятии) счёта-фактуры / УПД"; statusText = null; break;
            case "СвЗК": typeDoc = "Уведомление об уточнении счёта-фактуры / УПД"; statusText = null; break;
            default: typeDoc = func ?? "Счёт-фактура / УПД"; statusText = null; break;
        }
        if (statusText == null)
        {
            if (func == "СЧФ" || func == "СЧФДОП") statusText = "1 — счёт-фактура и передаточный документ (акт)";
        }

        var header = Blocks.Req(null, boxed: false, fontSize: 10.5, labelWidth: 0.27);
        Blocks.RN(header, "Счёт-фактура №", nomDoc);
        Blocks.RN(header, "от", dateDoc);
        if (nomIspr != null || dateIspr != null)
        {
            Blocks.RN(header, "Исправление №", nomIspr);
            Blocks.RN(header, "от", dateIspr);
        }
        if (imyaP != null) Blocks.RN(header, "Имя файла исправляемого документа (ИмяФайлИспрПрод)", imyaP);
        if (imyaPo != null) Blocks.RN(header, "Имя файла исправляемого документа покупателя (ИмяФайлИспрПок)", imyaPo);
        Blocks.R(header, "Тип документа", typeDoc);
        if (func != null) Blocks.R(header, "Функция (Функция)", func);
        Blocks.RN(header, "Статус", statusText);
        Blocks.RN(header, "Наименование документа (НаимДокОпр)", naimDokOpr);
        Blocks.RN(header, "Наименование документа по факту хозяйственной жизни (ПоФактХЖ)", poFact);
        if (uid != null) Blocks.RN(header, "Уникальный идентификатор документа (УИД)", uid);

        // --- Участники ---
        var prodList = new List<Party>();
        foreach (var e in H.Kids(c, svSch, "СвПрод")) { var p = Participants.Read(c, e); if (p != null) prodList.Add(p); }
        var buyerList = new List<Party>();
        foreach (var e in H.Kids(c, svSch, "СвПокуп")) { var p = Participants.Read(c, e); if (p != null) buyerList.Add(p); }

        var prod = prodList.FirstOrDefault();
        var buyer = buyerList.FirstOrDefault();

        // Грузоотправитель.
        string? gruzOtp = null;
        Party? gruzOtpParty = null;
        foreach (var go in H.Kids(c, svSch, "ГрузОт"))
        {
            foreach (var ch in go.Children)
            {
                if (ch.Name == "ОнЖе")
                {
                    ch.ConsumedElement = true;
                    ch.ConsumedText = true;
                    gruzOtp = Common.NonEmpty(gruzOtp, "он же");
                }
                else if (ch.Name == "ГрузОтпр")
                {
                    var p = Participants.Read(c, ch);
                    if (p != null)
                    {
                        gruzOtpParty = p;
                        gruzOtp = Common.NonEmpty(gruzOtp, Formatting.Fmt.OrDash(PartyLine(p)));
                    }
                }
                else
                {
                    go.ConsumedElement = true;
                    var extra = Participants.DescribeElement(c, ch);
                    gruzOtp = Common.NonEmpty(gruzOtp, extra);
                }
            }
        }
        var gruzPolList = new List<Party>();
        foreach (var e in H.Kids(c, svSch, "ГрузПолуч")) { var p = Participants.Read(c, e); if (p != null) gruzPolList.Add(p); }
        var gruzPol = gruzPolList.FirstOrDefault();

        // Платёжно-расчётные документы (СвПРД).
        var prdParts = new List<string>();
        foreach (var e in H.Kids(c, svSch, "СвПРД"))
        {
            var nom = H.AN(c, e, "НомерПРД");
            var dat = H.AN(c, e, "ДатаПРД");
            var sum = H.AN(c, e, "СуммаПРД");
            var s = "№ " + Formatting.Fmt.OrDash(nom) + " от " + Formatting.Fmt.OrDash(dat) + (sum != null ? ", сумма " + Formatting.Fmt.Money(sum) : "");
            prdParts.Add(s);
        }
        if (is501)
        {
            foreach (var e in H.Kids(c, svSch, "ДокПодтвОтгр"))
            {
                var nam = H.AN(c, e, "НаимДокОтгр");
                var nom = H.AN(c, e, "НомДокОтгр");
                var dat = H.AN(c, e, "ДатаДокОтгр");
                prdParts.Add(string.Join(" ", new[] { nam, nom != null ? "№ " + nom : null, dat != null ? "от " + dat : null }.Where(x => !string.IsNullOrWhiteSpace(x))));
            }
        }
        else
        {
            foreach (var e in H.Kids(c, svSch, "ДокПодтвОтгрНом"))
            {
                var s = Common.RkvDoc(c, e);
                if (!string.IsNullOrWhiteSpace(s)) prdParts.Add(s!);
            }
        }

        // Валюта.
        if (is501)
        {
            var den501 = H.Kid(c, svSch, "ДопСвФХЖ1");
            if (den501 != null)
            {
                naimOkv = H.AN(c, den501, "НаимОКВ");
                kursVal = H.AN(c, den501, "КурсВал");
            }
        }
        else
        {
            var den = H.Kid(c, svSch, "ДенИзм");
            if (den != null)
            {
                // В форматах 5.02/5.03 элементы КодОКВ, НаимОКВ, КурсВал — дочерние элементы ДенИзм.
                var kc = H.Kid(c, den, "КодОКВ");
                var nc = H.Kid(c, den, "НаимОКВ");
                var rc = H.Kid(c, den, "КурсВал");
                kodOkv = kc != null ? H.T(c, kc) : H.AN(c, den, "КодОКВ");
                naimOkv = nc != null ? H.T(c, nc) : H.AN(c, den, "НаимОКВ");
                kursVal = rc != null ? H.T(c, rc) : H.AN(c, den, "КурсВал");
            }
        }
        var valuta = Common.NonEmpty(naimOkv, kodOkv != null ? "код " + kodOkv : null);
        if (kursVal != null) valuta = Common.NonEmpty(valuta, "курс " + kursVal);

        // ИдГосКон и обстоятельства.
        string? idGosKon = null;
        if (is501)
        {
            var dop = H.Kid(c, svSch, "ДопСвФХЖ1");
            if (dop != null)
            {
                idGosKon = H.AN(c, dop, "ИдГосКон");
                var obst = H.AN(c, dop, "ОбстФормСЧФ");
                if (obst != null) Blocks.RN(header, "Обстоятельства формирования счёта-фактуры (ОбстФормСЧФ)", obst);
                var infGos = H.Kid(c, dop, "ИнфПродГосЗакКазн");
                if (infGos != null) AddGosZak(header, c, infGos, "ИнфПродГосЗакКазн");
                var factor = H.Kid(c, dop, "СвФактор");
                if (factor != null)
                {
                    var fp = Participants.Read(c, factor);
                    if (fp != null) Blocks.RN(header, "Сведения о факторе (СвФактор)", PartyLine(fp));
                }
                var osnUst = H.Kid(c, dop, "ОснУстДенТреб");
                if (osnUst != null) Blocks.RN(header, "Основание уступки денежного требования", Common.Osnovanie(c, osnUst));
            }
        }
        else
        {
            var dop = H.Kid(c, svSch, "ДопСвФХЖ1");
            if (dop != null)
            {
                idGosKon = H.AN(c, dop, "ИдГосКон");
                AddObst(header, c, dop, "СпОбстФСЧФ", "Специальные обстоятельства формирования счёта-фактуры (СпОбстФСЧФ)");
                AddObst(header, c, dop, "СпОбстФСЧФДОП", "Специальные обстоятельства формирования УПД, включающего счёт-фактуру (СпОбстФСЧФДОП)");
                AddObst(header, c, dop, "СпОбстФДОП", "Специальные обстоятельства формирования документа (СпОбстФДОП)");
                foreach (var vo in H.Kids(c, dop, "ВидОбяз"))
                {
                    var s = Common.NonEmpty(H.AN(c, vo, "НаимВидОбяз"), H.AN(c, vo, "КодВидОбяз") is { } k ? "код " + k : null);
                    if (s != null) header.Items.Add(new Requisite("Вид обязательства (ВидОбяз)", s));
                }
                var infGos = H.Kid(c, dop, "ИнфПродЗаГоскКазн") ?? H.Kid(c, dop, "ИнфПродЗаГосКазн");
                if (infGos != null) AddGosZak(header, c, infGos, infGos.Name);
                var factor = H.Kid(c, dop, "СвФактор");
                if (factor != null)
                {
                    var fp = Participants.Read(c, factor);
                    if (fp != null) Blocks.RN(header, "Сведения о факторе (СвФактор)", PartyLine(fp));
                }
                var osnUst = H.Kid(c, dop, "ОснУстДенТреб");
                if (osnUst != null) Blocks.RN(header, "Основание уступки денежного требования", Common.RkvDoc(c, osnUst));
                foreach (var e in H.Kids(c, dop, "СопрДокФХЖ"))
                {
                    var s = Common.RkvDoc(c, e);
                    if (s != null) header.Items.Add(new Requisite("Сопроводительный документ (СопрДокФХЖ)", s));
                }
            }
        }

        // --- Таблица товаров ---
        var table = H.Kid(c, doc, "ТаблСчФакт");
        var goods = new List<GoodsRow>();
        if (table != null)
        {
            foreach (var st in H.Kids(c, table, "СведТов"))
            {
                var g = new GoodsRow
                {
                    NomStr = H.AN(c, st, "НомСтр"),
                    NaimTov = H.AN(c, st, "НаимТов"),
                    Okei = H.AN(c, st, "ОКЕИ_Тов"),
                    DefOkei = H.AN(c, st, "ДефОКЕИ_Тов"),
                    KolTov = H.AN(c, st, "КолТов"),
                    CenaTov = H.AN(c, st, "ЦенаТов"),
                    StBezNds = H.AN(c, st, "СтТовБезНДС"),
                    NalSt = H.AN(c, st, "НалСт"),
                    StUchNal = H.AN(c, st, "СтТовУчНал"),
                    DefStUchNal = H.AN(c, st, "ДефСтТовУчНал"),
                    NaimEd = H.AN(c, st, "НаимЕдИзм"),
                };
                // Акциз и сумма налога.
                if (is501)
                {
                    g.NaimEd ??= H.AN(c, st, "ДефНаимЕдИзм");
                    g.Akciz = Common.SumChoice(c, H.Kid(c, st, "Акциз"));
                    g.SumNal = Common.SumChoice(c, H.Kid(c, st, "СумНал"));
                    foreach (var td in H.Kids(c, st, "СвТД"))
                    {
                        g.StranaKod.Add(H.AN(c, td, "КодПроисх") ?? "");
                        g.StranaKodRaw.Add(H.AN(c, td, "КодПроисх"));
                        g.NomerTD.Add(H.AN(c, td, "НомерТД") ?? "");
                        H.Skip(c, td, "ДефКодПроисх");
                    }
                }
                else
                {
                    var akc = H.Kid(c, st, "Акциз");
                    g.Akciz = akc != null ? Common.SumChoice(c, akc) : null;
                    var sumNal = H.Kid(c, st, "СумНал");
                    if (sumNal != null) g.SumNal = Common.SumChoice(c, sumNal);
                    foreach (var td in H.Kids(c, st, "СвДТ"))
                    {
                        g.StranaKod.Add(H.AN(c, td, "КодПроисх") ?? "");
                        g.StranaKodRaw.Add(H.AN(c, td, "КодПроисх"));
                        g.NomerTD.Add(H.AN(c, td, "НомерДТ") ?? "");
                    }
                }
                var dop = H.Kid(c, st, "ДопСведТов");
                if (dop != null)
                {
                    g.Dop = dop;
                    g.PrTovRab = H.AN(c, dop, "ПрТовРаб");
                    g.DopPriZn = H.AN(c, dop, "ДопПризн");
                    g.NaimEd ??= H.AN(c, dop, "НаимЕдИзм");
                    if (g.NaimEd == null) { var d = H.AN(c, dop, "ДефНаимЕдИзм"); g.NaimEd = d; }
                    g.Harakter = H.AN(c, dop, "ХарактерТов");
                    g.Sort = H.AN(c, dop, "СортТов");
                    g.Seria = H.AN(c, dop, "СерияТов");
                    g.Artikul = H.AN(c, dop, "АртикулТов");
                    g.KodTov = H.AN(c, dop, "КодТов");
                    g.KodKat = H.AN(c, dop, "КодКат");
                    g.KodVidTov = H.AN(c, dop, "КодВидТов");
                    g.KodVidPr = H.AN(c, dop, "КодВидПр");
                    g.Gtin = H.AN(c, dop, "ГТИН");
                    g.KodOkpd2 = H.AN(c, dop, "КодТовОКПД2") ?? H.AN(c, dop, "КодТовОКДП2");
                    g.DopInfPVidO = H.AN(c, dop, "ДопИнфПВидО");
                    g.KrNaimStrPr = H.AN(c, dop, "КрНаимСтрПр");
                    if (g.KrNaimStrPr == null)
                    {
                        var krs = H.Kid(c, dop, "КрНаимСтрПр");
                        if (krs != null) g.KrNaimStrPr = H.T(c, krs);
                    }
                    g.NadlOtp = H.AN(c, dop, "НадлОтп");
                    // Дополнительные сведения о товаре, не входящие в графы основной таблицы.
                    foreach (var sd in H.Kids(c, dop, "СопрДокТов"))
                    {
                        var s = Common.RkvDoc(c, sd);
                        if (s != null) g.SoprDok.Add(s);
                    }
                    var nua = H.Kid(c, dop, "НалУчАморт");
                    if (nua != null)
                    {
                        g.Amort = Common.NonEmpty(
                            H.AN(c, nua, "АмГруппа") is { } ag ? "амортизационная группа: " + ag : null,
                            H.AN(c, nua, "КодОКОФ") is { } okof ? "код ОКОФ: " + okof : null,
                            H.AN(c, nua, "СрПолИспОС") is { } spi ? "срок полезного использования: " + spi : null,
                            H.AN(c, nua, "ФактСрокИсп") is { } fsi ? "фактический срок использования: " + fsi : null);
                    }
                    var nv = H.Kid(c, dop, "СумНалВосст");
                    if (nv != null) g.SumNalVosst = Common.SumChoice(c, nv);
                }
                // Информация по строке товара (ИнфПолФХЖ2 внутри СведТов).
                foreach (var ch in st.Children)
                {
                    if (ch.Name == "ИнфПолФХЖ2")
                    {
                        ch.ConsumedElement = true;
                        var v = Common.TextInfos(c, st, "ИнфПолФХЖ2");
                        g.Infos.AddRange(v);
                        break;
                    }
                }
                // Прослеживаемость (разные места в 5.01 и 5.02/5.03).
                var prosParents = new List<XmlElem>();
                if (dop != null) prosParents.Add(dop);
                foreach (var parent in prosParents)
                {
                    foreach (var pr in H.Kids(c, parent, "СведПрослеж"))
                    {
                        g.Pros.Add(new TraceRow
                        {
                            Nom = H.AN(c, pr, "НомТовПрослеж"),
                            EdIzm = H.AN(c, pr, "ЕдИзмПрослеж"),
                            NaimEd = H.AN(c, pr, "НаимЕдИзмПрослеж"),
                            Kol = H.AN(c, pr, "КолВЕдПрослеж"),
                            Stoim = H.AN(c, pr, "СтТовБезНДСПрослеж"),
                            Dop = H.AN(c, pr, "ДопИнфПрослеж") ?? H.AN(c, pr, "ДопПрослеж"),
                        });
                    }
                    foreach (var nm in H.Kids(c, parent, "НомСредИдентТов"))
                    {
                        var kiz = new List<string>();
                        var upak = new List<string>();
                        foreach (var ch in nm.Children)
                        {
                            if (ch.Name == "КИЗ") { ch.ConsumedElement = true; var v = H.T(c, ch); if (v != null) kiz.Add(v); }
                            else if (ch.Name == "НомУпак") { ch.ConsumedElement = true; var v = H.T(c, ch); if (v != null) upak.Add(v); }
                        }
                        var idTrans = H.AN(c, nm, "ИдентТрансУпак");
                        var kolVed = H.AN(c, nm, "КолВедМарк");
                        var prPart = H.AN(c, nm, "ПрПартМарк");
                        g.Ident.Add(new IdentRow { Kiz = kiz, Upak = upak, IdTransUpak = idTrans, KolVedMark = kolVed, PrPartMark = prPart });
                    }
                    foreach (var gs in H.Kids(c, parent, "СвГосСист"))
                    {
                        var ids = new List<string>();
                        foreach (var idEl in H.Kids(c, gs, "ИдНомУчетЕд")) { var v = H.T(c, idEl); if (v != null) ids.Add(v); }
                        g.GosSys.Add(new GosSysRow { Name = H.AN(c, gs, "НаимГосСист"), UchEd = H.AN(c, gs, "УчетЕд"), Inaya = H.AN(c, gs, "ИнаяИнф"), Ids = ids });
                    }
                }
                goods.Add(g);
            }
        }

        // Итоги.
        var vsego = table != null ? H.Kid(c, table, "ВсегоОпл") : null;
        string? totalBez = null, totalUch = null, totalNal = null, totalKol = null, defTotalUch = null;
        if (vsego != null)
        {
            totalBez = H.AN(c, vsego, "СтТовБезНДСВсего");
            totalUch = H.AN(c, vsego, "СтТовУчНалВсего");
            defTotalUch = H.AN(c, vsego, "ДефСтТовУчНалВсего");
            totalNal = Common.SumChoice(c, H.Kid(c, vsego, "СумНалВсего"));
            if (is501)
            {
                var kn = H.Kid(c, vsego, "КолНеттоВс");
                if (kn != null) totalKol = H.T(c, kn);
            }
            else
            {
                totalKol = H.AN(c, vsego, "КолНеттоВс");
            }
        }

        // Передача / приёмка.
        var pered = H.Kid(c, doc, "СвПродПер");
        string? sodOper = null, vidOper = null, datePer = null, dateNach = null, dateOkon = null;
        string? osnPer = null, transport = null, pereVesh = null, datePereVesh = null, infPer3 = null;
        Party? peredLico = null;
        if (pered != null)
        {
            var svPer = H.Kid(c, pered, "СвПер");
            if (svPer != null)
            {
                sodOper = H.AN(c, svPer, "СодОпер");
                vidOper = H.AN(c, svPer, "ВидОпер");
                datePer = H.AN(c, svPer, "ДатаПер");
                dateNach = H.AN(c, svPer, "ДатаНачПер") ?? H.AN(c, svPer, "ДатаНач");
                dateOkon = H.AN(c, svPer, "ДатаОконПер") ?? H.AN(c, svPer, "ДатаОкон");

                // Основания.
                var osnParts = new List<string>();
                if (is501)
                {
                    foreach (var e in H.Kids(c, svPer, "ОснПер"))
                    {
                        var s = Common.Osnovanie(c, e);
                        if (s != null) osnParts.Add(s);
                    }
                }
                else
                {
                    foreach (var ch in svPer.Children)
                    {
                        if (ch.Name == "ОснПер")
                        {
                            ch.ConsumedElement = true;
                            var s = Common.RkvDoc(c, ch);
                            if (s != null) osnParts.Add(s);
                        }
                        else if (ch.Name == "БезДокОснПер")
                        {
                            ch.ConsumedElement = true;
                            H.T(c, ch);
                            osnParts.Add("основание передачи не указано (БезДокОснПер)");
                        }
                    }
                }
                osnPer = osnParts.Count > 0 ? string.Join("; ", osnParts) : null;

                var lico = H.Kid(c, svPer, "СвЛицПер");
                if (lico != null) peredLico = ReadPeredLico(c, lico);

                if (is501)
                {
                    var tg = H.Kid(c, svPer, "ТранГруз");
                    if (tg != null)
                    {
                        var tparts = new List<string>();
                        var st = H.AN(c, tg, "СвТранГруз");
                        if (st != null) tparts.Add(st);
                        foreach (var tn in H.Kids(c, tg, "ТранНакл"))
                        {
                            tparts.Add("транспортная накладная № " + Formatting.Fmt.OrDash(H.AN(c, tn, "НомТранНакл")) + " от " + Formatting.Fmt.OrDash(H.AN(c, tn, "ДатаТранНакл")));
                        }
                        var perev = H.Kid(c, tg, "Перевозчик");
                        if (perev != null)
                        {
                            var pp = Participants.Read(c, perev);
                            if (pp != null) tparts.Add("перевозчик: " + PartyLine(pp));
                        }
                        transport = tparts.Count > 0 ? string.Join("; ", tparts) : null;
                    }
                }
                else
                {
                    var tr = H.Kid(c, svPer, "Тран");
                    if (tr != null)
                    {
                        var tparts = new List<string>();
                        var st = H.AN(c, tr, "СвТран");
                        if (st != null) tparts.Add(st);
                        var ink = H.AN(c, tr, "Инкотермс");
                        if (ink != null) tparts.Add("Инкотермс " + ink + (H.AN(c, tr, "ВерИнкотермс") is { } v ? " (" + v + ")" : ""));
                        transport = tparts.Count > 0 ? string.Join("; ", tparts) : null;
                    }
                }
                var pv = H.Kid(c, svPer, "СвПерВещи");
                if (pv != null)
                {
                    datePereVesh = H.AN(c, pv, "ДатаПерВещ");
                    pereVesh = H.AN(c, pv, "СвПерВещ");
                    if (!is501)
                    {
                        var dpv = H.Kid(c, pv, "ДокПерВещ");
                        if (dpv != null)
                        {
                            var s = Common.RkvDoc(c, dpv);
                            pereVesh = Common.NonEmpty(pereVesh, s != null ? "документ: " + s : null);
                        }
                    }
                }
            }
            var inf3 = H.Kid(c, pered, "ИнфПолФХЖ3");
            if (inf3 != null)
            {
                var parts = new List<string>();
                var idf = H.AN(c, inf3, "ИдФайлИнфПол");
                if (idf != null) parts.Add("ИдФайлИнфПол: " + idf);
                parts.AddRange(Common.TextInfos(c, inf3, "ТекстИнф"));
                infPer3 = parts.Count > 0 ? string.Join("; ", parts) : null;
            }
        }

        // ИнфПолФХЖ1.
        var inf1Parts = new List<string>();
        var inf1 = H.Kid(c, svSch, "ИнфПолФХЖ1");
        if (inf1 != null)
        {
            var idf = H.AN(c, inf1, "ИдФайлИнфПол");
            if (idf != null) inf1Parts.Add("ИдФайлИнфПол: " + idf);
            inf1Parts.AddRange(Common.TextInfos(c, inf1, "ТекстИнф"));
        }

        // Подписанты.
        var signers = new List<Signer>();
        foreach (var e in H.Kids(c, doc, "Подписант"))
        {
            if (e.HasChild("ФЛ") || e.HasChild("ИП") || e.HasChild("ЮЛ")) signers.Add(Signers.ReadV501(c, e));
            else signers.Add(Signers.ReadV5(c, e));
        }
        var osnDoverSost = H.Kid(c, doc, "ОснДоверОргСост");
        string? osnDoverSostStr = osnDoverSost != null ? Common.RkvDoc(c, osnDoverSost) : null;

        // ===== Сборка печатной формы =====
        var title = typeDoc;
        if (nomDoc != null) title += " № " + nomDoc + (dateDoc != null ? " от " + dateDoc : "");
        form.Title = title;
        form.Subtitle = "Форма счёта-фактуры (постановление Правительства РФ № 1137) / УПД (приказ ФНС России)";
        form.FormCaption = $"{typeDoc}, формат {version}";

        // Заголовочный блок: реквизиты счёта-фактуры.
        form.Blocks.Add(header);

        var req = Blocks.Req(null, boxed: true, fontSize: 9.0, labelWidth: 0.27);
        if (is501 && nomIspr != null) Blocks.RN(req, "Исправление", "№ " + Formatting.Fmt.OrDash(nomIspr) + " от " + Formatting.Fmt.OrDash(dateIspr));
        Blocks.R(req, "Продавец (2)", prod != null ? Formatting.Fmt.OrDash(prod.DisplayName) : null);
        Blocks.R(req, "Адрес (2а)", prod?.Address);
        Blocks.R(req, "ИНН/КПП продавца (2б)", prod != null ? Formatting.Fmt.OrDash(prod.InnKpp) : null);
        Blocks.R(req, "Грузоотправитель и его адрес (3)", gruzOtp != null ? gruzOtp + (gruzOtpParty?.Address != null ? ", " + gruzOtpParty.Address : "") : null);
        Blocks.R(req, "Грузополучатель и его адрес (4)", gruzPol != null ? PartyLine(gruzPol) : null);
        Blocks.R(req, "К платёжно-расчётному документу (5)", prdParts.Count > 0 ? string.Join("; ", prdParts) : null);
        Blocks.R(req, "Покупатель (6)", buyer != null ? Formatting.Fmt.OrDash(buyer.DisplayName) : null);
        Blocks.R(req, "Адрес (6а)", buyer?.Address);
        Blocks.R(req, "ИНН/КПП покупателя (6б)", buyer != null ? Formatting.Fmt.OrDash(buyer.InnKpp) : null);
        Blocks.R(req, "Валюта: наименование, код (7)", valuta);
        Blocks.R(req, "Идентификатор государственного контракта, договора (соглашения) (8)", idGosKon);
        if (osnDoverSostStr != null) Blocks.RN(req, "Основание полномочий составителя (ОснДоверОргСост)", osnDoverSostStr);
        if (naimekSub != null) Blocks.RN(req, "Составитель документа (НаимЭконСубСост)", naimekSub);
        if (soglsStr != null) Blocks.RN(req, "Согласованная структура дополнительных полей (СоглСтрДопИнф)", soglsStr);
        if (dateInf != null || vremInf != null) Blocks.RN(req, "Дата и время формирования файла", Common.NonEmpty(dateInf, vremInf));
        if (inf1Parts.Count > 0) Blocks.RN(req, "Информация продавца (ИнфПолФХЖ1)", string.Join("; ", inf1Parts));
        form.Blocks.Add(req);

        // Дополнительные участники (если продавцов/покупателей несколько).
        if (prodList.Count > 1 || buyerList.Count > 1)
        {
            var extra = Blocks.Req("Дополнительные участники документа", boxed: true, fontSize: 8.5, labelWidth: 0.25);
            for (int i = 0; i < prodList.Count; i++) extra.Items.Add(new Requisite($"Продавец {i + 1}", PartyLine(prodList[i])));
            for (int i = 0; i < buyerList.Count; i++) extra.Items.Add(new Requisite($"Покупатель {i + 1}", PartyLine(buyerList[i])));
            foreach (var gp in gruzPolList) extra.Items.Add(new Requisite("Грузополучатель", PartyLine(gp)));
            form.Blocks.Add(extra);
        }

        // Таблица товаров.
        form.Blocks.Add(BuildGoodsTable(c, goods, totalBez, totalNal, totalUch, totalKol, version, is501, nomIspr, dateIspr, signers.Count));

        // Блок передачи (для УПД / ДОП) — только если есть данные.
        if (pered != null)
        {
            var per = Blocks.Req("Сведения о передаче (сдаче) / приёмке (СвПродПер)", boxed: true, fontSize: 9.0, labelWidth: 0.30);
            Blocks.RN(per, "Содержание операции (СодОпер)", sodOper);
            Blocks.RN(per, "Вид операции (ВидОпер)", vidOper);
            Blocks.RN(per, "Дата передачи (сдачи) (ДатаПер)", datePer);
            Blocks.RN(per, "Дата начала (ДатаНач)", dateNach);
            Blocks.RN(per, "Дата окончания (ДатаОкон)", dateOkon);
            Blocks.RN(per, "Основание передачи (сдачи) / получения (приёмки) (ОснПер)", osnPer);
            if (peredLico != null) Blocks.RN(per, "Лицо, ответственное за передачу", PartyLine(peredLico));
            Blocks.RN(per, "Данные о транспортировке и грузе", transport);
            Blocks.RN(per, "Сведения о передаче вещей (СвПерВещ)", pereVesh);
            Blocks.RN(per, "Дата передачи вещей (ДатаПерВещ)", datePereVesh);
            Blocks.RN(per, "Иные сведения о передаче (ИнфПолФХЖ3)", infPer3);
            if (per.Items.Count > 0) form.Blocks.Add(per);
        }
        else if (pered == null && is501)
        {
            // В 5.01 сведения о передаче отсутствуют — блок не выводим.
        }

        // Подписанты.
        if (signers.Count > 0)
        {
            var blk = new TableBlock
            {
                Title = "Подписанты",
                FontSize = 8.5,
                Note = "Сведения о подписантах приведены по данным XML-документа. Отображение подписи не является проверкой её подлинности.",
            };
            blk.Columns.Add(new TableColumn { Header = "№", Weight = 0.4, Align = TextAlign.Center });
            blk.Columns.Add(new TableColumn { Header = "Должность", Weight = 2.2 });
            blk.Columns.Add(new TableColumn { Header = "ФИО / организация", Weight = 3.0 });
            blk.Columns.Add(new TableColumn { Header = "Иные сведения (полномочия, доверенность)", Weight = 4.2 });
            int n = 0;
            foreach (var s in signers)
            {
                n++;
                var det = new List<string>();
                if (!string.IsNullOrWhiteSpace(s.Org)) det.Add(s.Org!);
                if (!string.IsNullOrWhiteSpace(s.Inn)) det.Add("ИНН " + s.Inn);
                if (!string.IsNullOrWhiteSpace(s.Basis)) det.Add("Основание полномочий: " + s.Basis);
                if (!string.IsNullOrWhiteSpace(s.Other)) det.Add(s.Other!);
                det.AddRange(s.Details);
                blk.Rows.Add(Blocks.Row(false,
                    Blocks.C(n.ToString(), align: TextAlign.Center),
                    Blocks.C(s.Position ?? ""),
                    Blocks.C(s.Fio ?? ""),
                    Blocks.C(string.Join("; ", det))));
            }
            form.Blocks.Add(blk);
        }

        // Дополнительные сведения по товарам (для 5.02/5.03: ДопСведТов с нестандартными полями).
        AddExtraGoodsInfo(form, c, goods);

        // Банковские реквизиты и прочие сведения участников.
        Blocks.AddPartyExtra(c, "Продавец", prod);
        if (gruzOtpParty != null) Blocks.AddPartyExtra(c, "Грузоотправитель", gruzOtpParty);
        Blocks.AddPartyExtra(c, "Грузополучатель", gruzPol);
        Blocks.AddPartyExtra(c, "Покупатель", buyer);
        for (int i = 1; i < prodList.Count; i++) Blocks.AddPartyExtra(c, $"Продавец {i + 1}", prodList[i]);
        for (int i = 1; i < buyerList.Count; i++) Blocks.AddPartyExtra(c, $"Покупатель {i + 1}", buyerList[i]);

        // Предупреждения о неполноте (не подставляем вымышленные значения).
        if (goods.Count == 0 && (func is "СЧФ" or "СЧФДОП" or "ДОП"))
            form.Warnings.Add("В документе отсутствует таблица товаров (ТаблСчФакт) — это допустимо для уведомлений, но не для счёта-фактуры или УПД.");

        form.ExtraItems.AddRange(Residual.Collect(root));
        return form;
    }

    private static void AddObst(RequisitesBlock header, FormatContext c, XmlElem dop, string attr, string label)
    {
        var v = H.AN(c, dop, attr);
        if (v == null) return;
        header.Items.Add(new Requisite(label, v));
    }

    private static void AddGosZak(RequisitesBlock b, FormatContext c, XmlElem e, string title)
    {
        var parts = new List<string>();
        void Add(string attr, string name)
        {
            var v = H.AN(c, e, attr);
            if (v != null) parts.Add(name + ": " + v);
        }
        Add("НомерГосКонт", "номер госконтракта");
        Add("ДатаГосКонт", "дата госконтракта");
        Add("ЛицСчетПрод", "лицевой счёт продавца");
        Add("КодПродБюджКласс", "код бюджетной классификации");
        Add("КодЦелиПрод", "код цели");
        Add("КодКазначПрод", "код казначейства");
        Add("НаимКазначПрод", "наименование казначейства");
        if (parts.Count > 0) b.Items.Add(new Requisite(title, string.Join("; ", parts)));
    }

    private static Party? ReadPeredLico(FormatContext c, XmlElem lico)
    {
        lico.ConsumedElement = true;
        foreach (var ch in lico.Children)
        {
            switch (ch.Name)
            {
                case "РабОргПрод":
                {
                    ch.ConsumedElement = true;
                    var p = new Party { Fio = Common.TakeFio(c, ch.Child("ФИО")), Position = H.AN(c, ch, "Должность"), Other = H.AN(c, ch, "ИныеСвед") };
                    var op = H.AN(c, ch, "ОснПолн");
                    if (op != null) p.Extra.Add("Основание полномочий: " + op);
                    return p;
                }
                case "ИнЛицо":
                {
                    ch.ConsumedElement = true;
                    foreach (var ch2 in ch.Children)
                    {
                        if (ch2.Name == "ПредОргПер")
                        {
                            ch2.ConsumedElement = true;
                            var p = new Party
                            {
                                Fio = Common.TakeFio(c, ch2.Child("ФИО")),
                                Position = H.AN(c, ch2, "Должность"),
                                Other = H.AN(c, ch2, "ИныеСвед"),
                                Name = H.AN(c, ch2, "НаимОргПер"),
                                Inn = H.AN(c, ch2, "ИННЮЛПер") ?? H.AN(c, ch2, "ИННОргПер"),
                            };
                            var dv = H.AN(c, ch2, "ОснДоверОргПер");
                            if (dv != null) p.Extra.Add("Основание доверия организации: " + dv);
                            var pol = H.AN(c, ch2, "ОснПолнПредПер");
                            if (pol != null) p.Extra.Add("Основание полномочий представителя: " + pol);
                            var d1 = H.Kid(c, ch2, "ОснДоверОргПер");
                            if (d1 != null) { var s = Common.RkvDoc(c, d1); if (s != null) p.Extra.Add("Основание доверия организации: " + s); }
                            var d2 = H.Kid(c, ch2, "ОснПолнПредПер");
                            if (d2 != null) { var s = Common.RkvDoc(c, d2); if (s != null) p.Extra.Add("Основание полномочий представителя: " + s); }
                            return p;
                        }
                        if (ch2.Name == "ФЛПер")
                        {
                            ch2.ConsumedElement = true;
                            var p = new Party
                            {
                                Fio = Common.TakeFio(c, ch2.Child("ФИО")),
                                Inn = H.AN(c, ch2, "ИННФЛПер") ?? H.AN(c, ch2, "ИННФЛ"),
                                Other = H.AN(c, ch2, "ИныеСвед"),
                            };
                            var dv = H.AN(c, ch2, "ОснДоверФЛ");
                            if (dv != null) p.Extra.Add("Основание доверия физлица: " + dv);
                            var d = H.Kid(c, ch2, "ОснДоверФЛ");
                            if (d != null) { var s = Common.RkvDoc(c, d); if (s != null) p.Extra.Add("Основание доверия физлица: " + s); }
                            return p;
                        }
                    }
                    break;
                }
                default:
                    // Неизвестный вариант — опишем как есть.
                    var desc = Participants.DescribeElement(c, ch);
                    return new Party { Fio = desc };
            }
        }
        return null;
    }

    private static string PartyLine(Party p)
    {
        var parts = new List<string>();
        var nm = p.DisplayName;
        if (!string.IsNullOrWhiteSpace(nm)) parts.Add(nm);
        if (!string.IsNullOrWhiteSpace(p.Position)) parts.Add(p.Position!);
        if (!string.IsNullOrWhiteSpace(p.Fio) && !string.Equals(p.Fio, nm, StringComparison.Ordinal)) parts.Add(p.Fio!);
        if (!string.IsNullOrWhiteSpace(p.InnKpp)) parts.Add(p.InnKpp);
        if (!string.IsNullOrWhiteSpace(p.Inn) && string.IsNullOrWhiteSpace(p.InnKpp)) parts.Add("ИНН " + p.Inn);
        if (!string.IsNullOrWhiteSpace(p.Address)) parts.Add(p.Address!);
        if (!string.IsNullOrWhiteSpace(p.CountryName)) parts.Add(p.CountryName!);
        if (!string.IsNullOrWhiteSpace(p.CountryCode)) parts.Add("код страны " + p.CountryCode);
        if (!string.IsNullOrWhiteSpace(p.Registration)) parts.Add("ОГРНИП " + p.Registration);
        if (!string.IsNullOrWhiteSpace(p.Ogrn)) parts.Add("ОГРН " + p.Ogrn);
        if (!string.IsNullOrWhiteSpace(p.Ident)) parts.Add("идентификатор " + p.Ident);
        if (!string.IsNullOrWhiteSpace(p.Other)) parts.Add(p.Other!);
        foreach (var x in p.Extra) if (!string.IsNullOrWhiteSpace(x)) parts.Add(x);
        return string.Join(", ", parts);
    }

    private sealed class GoodsRow
    {
        public string? NomStr, NaimTov, Okei, DefOkei, KolTov, CenaTov, StBezNds, NalSt, StUchNal, DefStUchNal;
        public string? Akciz, SumNal;
        public XmlElem? Dop;
        public string? PrTovRab, DopPriZn, NaimEd, Harakter, Sort, Seria, Artikul, KodTov, KodKat, KodVidTov, KodVidPr, Gtin, KodOkpd2, DopInfPVidO, KrNaimStrPr, NadlOtp;
        public List<string> StranaKod = new();
        public List<string?> StranaKodRaw = new();
        public List<string> NomerTD = new();
        public List<TraceRow> Pros = new();
        public List<IdentRow> Ident = new();
        public List<GosSysRow> GosSys = new();
        public List<string> SoprDok = new();
        public string? Amort, SumNalVosst;
        public List<string> Infos = new();
    }

    private sealed class TraceRow { public string? Nom, EdIzm, NaimEd, Kol, Stoim, Dop; }
    private sealed class IdentRow { public List<string> Kiz = new(); public List<string> Upak = new(); public string? IdTransUpak, KolVedMark, PrPartMark; }
    private sealed class GosSysRow { public string? Name, UchEd, Inaya; public List<string> Ids = new(); }

    private static TableBlock BuildGoodsTable(FormatContext c, List<GoodsRow> goods, string? totalBez, string? totalNal, string? totalUch,
        string? totalKol, string? version, bool is501, string? nomIspr, string? dateIspr, int signerCount)
    {
        var t = new TableBlock
        {
            Title = "Таблица счёта-фактуры (товары, работы, услуги, имущественные права)",
            FontSize = 7.0,
            EmptyText = "Таблица товаров в документе отсутствует.",
        };
        // Колонки в соответствии с нумерацией граф счёта-фактуры / УПД.
        void Col(string h, double w, TextAlign a = TextAlign.Left) => t.Columns.Add(new TableColumn { Header = h, Weight = w, Align = a });
        Col("1\n№ п/п", 0.55, TextAlign.Center);
        Col("1а\nНаименование товара (описание работ, услуг), имущественного права", 3.0);
        Col("1а\nХарактеристика / артикул / код", 1.7);
        Col("1б\nКод вида товара", 0.9, TextAlign.Center);
        Col("2\nКод ед. изм.", 0.7, TextAlign.Center);
        Col("2а\nЕд. изм.", 0.8, TextAlign.Center);
        Col("3\nКоличество", 1.0, TextAlign.Right);
        Col("4\nЦена за ед.", 1.1, TextAlign.Right);
        Col("5\nСтоимость без налога — всего", 1.3, TextAlign.Right);
        Col("6\nВ том числе сумма акциза", 0.9, TextAlign.Right);
        Col("7\nНалоговая ставка", 0.85, TextAlign.Center);
        Col("8\nСумма налога", 1.15, TextAlign.Right);
        Col("9\nСтоимость с налогом — всего", 1.3, TextAlign.Right);
        Col("10\nЦифровой код страны происхождения", 0.75, TextAlign.Center);
        Col("10а\nКраткое наименование страны", 1.0);
        Col("11\nРег. № декларации / партии", 1.3);
        Col("12\nКод ед. изм. прослеживаемости", 1.0);
        Col("13\nКоличество прослеживаемости", 1.0, TextAlign.Right);
        Col("14\nСтоимость прослеживаемого товара без НДС", 1.15, TextAlign.Right);

        foreach (var g in goods)
        {
            var row = new TableRow();
            row.Cells.Add(Blocks.C(g.NomStr ?? "", align: TextAlign.Center, noWrap: true));

            // Наименование + характеристика/артикул/код.
            var desc = new List<string>();
            if (!string.IsNullOrWhiteSpace(g.NaimTov)) desc.Add(g.NaimTov!);
            if (!string.IsNullOrWhiteSpace(g.Harakter)) desc.Add("Характеристика: " + g.Harakter);
            if (!string.IsNullOrWhiteSpace(g.Artikul)) desc.Add("Артикул: " + g.Artikul);
            if (!string.IsNullOrWhiteSpace(g.KodTov)) desc.Add("Код: " + g.KodTov);
            row.Cells.Add(Blocks.C(string.Join("\n", desc)));

            var extra = new List<string>();
            if (!string.IsNullOrWhiteSpace(g.PrTovRab)) extra.Add("Признак: " + g.PrTovRab);
            if (!string.IsNullOrWhiteSpace(g.DopPriZn)) extra.Add("Доп. признак: " + g.DopPriZn);
            if (!string.IsNullOrWhiteSpace(g.Sort)) extra.Add("Сорт: " + g.Sort);
            if (!string.IsNullOrWhiteSpace(g.Seria)) extra.Add("Серия: " + g.Seria);
            if (!string.IsNullOrWhiteSpace(g.Gtin)) extra.Add("ГТИН: " + g.Gtin);
            if (!string.IsNullOrWhiteSpace(g.KodKat)) extra.Add("Код каталога: " + g.KodKat);
            if (!string.IsNullOrWhiteSpace(g.KodVidPr)) extra.Add("Код вида продукции: " + g.KodVidPr);
            if (!string.IsNullOrWhiteSpace(g.KodOkpd2)) extra.Add("ОКПД2: " + g.KodOkpd2);
            if (!string.IsNullOrWhiteSpace(g.DopInfPVidO)) extra.Add("Доп. инф. по видам операций: " + g.DopInfPVidO);
            if (!string.IsNullOrWhiteSpace(g.KrNaimStrPr)) extra.Add("Краткое наименование страны: " + g.KrNaimStrPr);
            if (!string.IsNullOrWhiteSpace(g.NadlOtp)) extra.Add("Заказанное количество: " + g.NadlOtp);
            row.Cells.Add(Blocks.C(string.Join("\n", extra)));
            row.Cells.Add(Blocks.C(g.KodVidTov ?? "", align: TextAlign.Center));
            row.Cells.Add(Blocks.C(g.Okei ?? g.DefOkei ?? "", align: TextAlign.Center));
            row.Cells.Add(Blocks.C(g.NaimEd ?? "", align: TextAlign.Center));
            row.Cells.Add(Blocks.C(Formatting.Fmt.Qty(g.KolTov), align: TextAlign.Right));
            row.Cells.Add(Blocks.C(Formatting.Fmt.Price(g.CenaTov), align: TextAlign.Right));
            row.Cells.Add(Blocks.C(Formatting.Fmt.Money(g.StBezNds), align: TextAlign.Right));
            row.Cells.Add(Blocks.C(g.Akciz ?? "", align: TextAlign.Right));
            row.Cells.Add(Blocks.C(g.NalSt ?? "", align: TextAlign.Center));
            row.Cells.Add(Blocks.C(g.SumNal ?? "", align: TextAlign.Right));
            row.Cells.Add(Blocks.C(Formatting.Fmt.Money(g.StUchNal ?? g.DefStUchNal), align: TextAlign.Right));
            row.Cells.Add(Blocks.C(string.Join("\n", g.StranaKod.Where(s => s.Length > 0)), align: TextAlign.Center));
            row.Cells.Add(Blocks.C(string.Join("\n", g.StranaKod.Select(CountryName).Where(s => s.Length > 0))));
            row.Cells.Add(Blocks.C(string.Join("\n", g.NomerTD.Where(s => s.Length > 0))));
            row.Cells.Add(Blocks.C(string.Join("\n", g.Pros.Select(p => p.Nom).Where(s => !string.IsNullOrWhiteSpace(s)))));
            row.Cells.Add(Blocks.C(string.Join("\n", g.Pros.Select(p => Formatting.Fmt.Qty(p.Kol)).Where(s => s.Length > 0)), align: TextAlign.Right));
            row.Cells.Add(Blocks.C(string.Join("\n", g.Pros.Select(p => Formatting.Fmt.Money(p.Stoim)).Where(s => s.Length > 0)), align: TextAlign.Right));
            t.Rows.Add(row);
        }

        // Строка «Всего к оплате».
        var total = new TableRow { IsTotal = true, Bold = true };
        total.Cells.Add(new TableCell("Всего к оплате (9)", colSpan: 8, bold: true));
        total.Cells.Add(new TableCell(totalBez != null ? Formatting.Fmt.Money(totalBez) : "", bold: true, align: TextAlign.Right));
        total.Cells.Add(new TableCell("Х", bold: true, align: TextAlign.Center));
        total.Cells.Add(new TableCell("", bold: true));
        total.Cells.Add(new TableCell(totalNal ?? "", bold: true, align: TextAlign.Right));
        total.Cells.Add(new TableCell(totalUch != null ? Formatting.Fmt.Money(totalUch) : "", bold: true, align: TextAlign.Right));
        total.Cells.Add(new TableCell("", bold: true, colSpan: 7));
        t.FooterRows.Add(total);

        return t;
    }

    private static string CountryName(string code)
    {
        return code switch
        {
            "112" => "Беларусь",
            "398" => "Казахстан",
            "417" => "Кыргызстан",
            "643" => "Россия",
            "051" => "Армения",
            _ => "",
        };
    }

    private static void AddExtraGoodsInfo(PrintForm form, FormatContext c, List<GoodsRow> goods)
    {
        // Дополнительные сведения, которые не поместились в графы основной таблицы.
        bool any = false;
        foreach (var g in goods)
        {
            if (g.Pros.Any(p => !string.IsNullOrWhiteSpace(p.NaimEd) || !string.IsNullOrWhiteSpace(p.EdIzm) || !string.IsNullOrWhiteSpace(p.Dop))
                || g.Ident.Count > 0 || g.GosSys.Count > 0 || g.SoprDok.Count > 0 || g.Amort != null || g.SumNalVosst != null || g.Infos.Count > 0
                || g.SoprDok.Count > 0)
            {
                any = true;
                break;
            }
        }
        if (!any) return;

        var t = new TableBlock
        {
            Title = "Дополнительные сведения о товарах (прослеживаемость, средства идентификации, государственные системы)",
            FontSize = 7.5,
        };
        t.Columns.Add(new TableColumn { Header = "№ строки", Weight = 0.6, Align = TextAlign.Center });
        t.Columns.Add(new TableColumn { Header = "Наименование товара", Weight = 2.5 });
        t.Columns.Add(new TableColumn { Header = "Сведения", Weight = 6.0 });
        foreach (var g in goods)
        {
            var lines = new List<string>();
            foreach (var p in g.Pros)
            {
                var pp = new List<string>();
                if (!string.IsNullOrWhiteSpace(p.Nom)) pp.Add("НомТовПрослеж: " + p.Nom);
                if (!string.IsNullOrWhiteSpace(p.EdIzm)) pp.Add("ЕдИзмПрослеж: " + p.EdIzm);
                if (!string.IsNullOrWhiteSpace(p.NaimEd)) pp.Add("НаимЕдИзмПрослеж: " + p.NaimEd);
                if (!string.IsNullOrWhiteSpace(p.Kol)) pp.Add("КолВЕдПрослеж: " + Formatting.Fmt.Qty(p.Kol));
                if (!string.IsNullOrWhiteSpace(p.Stoim)) pp.Add("СтТовБезНДСПрослеж: " + Formatting.Fmt.Money(p.Stoim));
                if (!string.IsNullOrWhiteSpace(p.Dop)) pp.Add("ДопИнфПрослеж: " + p.Dop);
                if (pp.Count > 0) lines.Add("Прослеживаемость: " + string.Join(", ", pp));
            }
            foreach (var id in g.Ident)
            {
                var pp = new List<string>();
                if (id.Kiz.Count > 0) pp.Add("КИЗ: " + string.Join(", ", id.Kiz));
                if (id.Upak.Count > 0) pp.Add("НомУпак: " + string.Join(", ", id.Upak));
                if (!string.IsNullOrWhiteSpace(id.IdTransUpak)) pp.Add("ИдентТрансУпак: " + id.IdTransUpak);
                if (!string.IsNullOrWhiteSpace(id.KolVedMark)) pp.Add("КолВедМарк: " + id.KolVedMark);
                if (!string.IsNullOrWhiteSpace(id.PrPartMark)) pp.Add("ПрПартМарк: " + id.PrPartMark);
                if (pp.Count > 0) lines.Add("Средства идентификации: " + string.Join("; ", pp));
            }
            foreach (var gs in g.GosSys)
            {
                var pp = new List<string>();
                if (!string.IsNullOrWhiteSpace(gs.Name)) pp.Add("НаимГосСист: " + gs.Name);
                if (!string.IsNullOrWhiteSpace(gs.UchEd)) pp.Add("УчетЕд: " + gs.UchEd);
                if (gs.Ids.Count > 0) pp.Add("ИдНомУчетЕд: " + string.Join(", ", gs.Ids));
                if (!string.IsNullOrWhiteSpace(gs.Inaya)) pp.Add("ИнаяИнф: " + gs.Inaya);
                if (pp.Count > 0) lines.Add("Государственная система: " + string.Join(", ", pp));
            }
            if (g.Infos.Count > 0) lines.Add("Информация по строке товара (ИнфПолФХЖ2): " + string.Join("; ", g.Infos));
            foreach (var sd in g.SoprDok) if (!string.IsNullOrWhiteSpace(sd)) lines.Add("Сопроводительный документ (СопрДокТов): " + sd);
            if (!string.IsNullOrWhiteSpace(g.Amort)) lines.Add("Налоговый учёт амортизации (НалУчАморт): " + g.Amort);
            if (!string.IsNullOrWhiteSpace(g.SumNalVosst)) lines.Add("Сумма налога восстановленная (СумНалВосст): " + g.SumNalVosst);
            if (lines.Count > 0)
            {
                t.Rows.Add(Blocks.Row(false,
                    Blocks.C(g.NomStr ?? "", align: TextAlign.Center),
                    Blocks.C(g.NaimTov ?? ""),
                    Blocks.C(string.Join("\n", lines))));
            }
        }
        form.Blocks.Add(t);
    }

    private PrintForm BuildSimplified(FormatContext c)
    {
        // Упрощённая структура встречается в самодельных выгрузках; отображаем реквизиты СвСчФакт и всё остальное как «прочие».
        var form = new PrintForm { Title = "Счёт-фактура / УПД (упрощённая структура)" };
        var sv = c.Root.Child("СвСчФакт")!;
        var req = Blocks.Req("Сведения о счёте-фактуре", boxed: true, fontSize: 9.5, labelWidth: 0.35);
        var nom = H.AN(c, sv, "НомерСчФ") ?? H.AN(c, sv, "НомерДок");
        var dat = H.AN(c, sv, "ДатаСчФ") ?? H.AN(c, sv, "ДатаДок");
        Blocks.RN(req, "Номер", nom);
        Blocks.RN(req, "Дата", dat);
        foreach (var a in sv.Attributes.ToList())
        {
            if (a.Name is "НомерСчФ" or "ДатаСчФ" or "НомерДок" or "ДатаДок") continue;
            H.AN(c, sv, a.Name);
            req.Items.Add(new Requisite(a.Name + (Labels.TryGet(a.Name, out var l) ? " — " + l : ""), a.Value));
        }
        foreach (var ch in sv.Children)
        {
            ch.ConsumedElement = true;
            if (ch.Children.Count == 0)
            {
                var v = H.T(c, ch);
                req.Items.Add(new Requisite(ch.Name + (Labels.TryGet(ch.Name, out var l) ? " — " + l : ""), string.IsNullOrWhiteSpace(v) ? "—" : v));
            }
            else
            {
                foreach (var a in ch.Attributes.ToList())
                {
                    var v = H.AN(c, ch, a.Name);
                    if (v != null) req.Items.Add(new Requisite(ch.Name + " / @" + a.Name + (Labels.TryGet(a.Name, out var l) ? " — " + l : ""), v));
                }
                foreach (var ch2 in ch.Children) req.Items.Add(new Requisite(ch.Name + " / " + ch2.Name, Participants.DescribeElement(c, ch2)));
            }
        }
        form.Blocks.Add(req);
        form.ExtraItems.AddRange(Residual.Collect(c.Root));
        return form;
    }
}
