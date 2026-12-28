using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WikiNatin.Data.Migrations
{
    // The words that mean the same in the search, to start with. An Admin can change them in Settings, Search.
    public partial class InitialCreate
    {
        // A group on each line: Taglish short forms, abbreviations, and Tagalog words with their English ones.
        private const string SpellingVariants =
            """
            hindi di d
            yung iyong ung
            ako aq
            kasi kse kc
            lang lng
            naman nmn
            pwede puwede pde
            wala wla
            mayroon meron
            dito d2
            sino cno
            saan san
            siya sya
            kailan kelan
            kailangan kelangan
            bakit bkt
            salamat slmt
            paki pki
            please pls plz
            password pwd pw
            message msg
            number nbr
            document doc
            mga mnga
            kung kng
            paano pano pno
            ano anu
            ganoon ganun ganon gnun
            ganito gnito gnto
            ganyan ganiyan gnyan
            kapag pag kpag
            kaya kya
            para pra
            dahil dhil
            muna mna
            talaga tlga tlaga
            sobra sbra
            din rin
            doon dun
            diyan dyan
            nandito andito narito
            nandiyan nandyan andyan
            nandoon nandun andun naroon
            nasaan nasan asan
            iyan yan
            iyon yun yon
            ito eto heto
            ikaw ikw
            tayo tau
            kayo kau
            kami kmi
            sila cla
            natin ntin
            namin nmin
            ninyo niyo nyo
            niya nya
            kanya kaniya
            nila nla
            ngayon ngaun ngyon ngyn
            kahapon khapon khpon
            kanina knina
            mamaya mamya mmya
            palagi lagi plagi
            ulit uli ult
            agad agd
            lahat lht
            marami dami mrami
            kaunti konti onti knti
            walang wlang
            tapos tpos
            habang hbang
            siguro cguro cgro
            sige cge sge
            oo opo
            gusto gsto gus2
            ayaw ayw
            sabi sbi
            kahit khit
            dapat dpt
            pala pla
            baka bka
            parang prang
            gumagana nagana
            patulong pahelp pa-help
            pacheck pa-check pakicheck paki-check
            paayos pa-ayos pakiayos paki-ayos
            pareset pa-reset pakireset paki-reset
            pasend pa-send pakisend paki-send
            paupdate pa-update pakiupdate paki-update
            painstall pa-install pakiinstall paki-install
            okay ok okey oks
            you u
            your ur
            thanks thx tnx ty
            because bcoz cuz coz
            before b4
            people ppl
            tomorrow tmrw tmr
            text txt
            urgent asap madalian
            information info impormasyon
            example halimbawa
            picture pic photo image larawan litrato
            pictures pics photos images
            question tanong tnong
            answer sagot
            problem prob issue problema
            problems issues
            request req
            requirements reqs
            reference ref
            schedule sched iskedyul
            temporary temp
            permanent perm
            maximum max
            minimum min
            average avg
            estimate est
            quantity qty
            amount amt
            percent pct
            original orig
            previous prev
            available avail
            standard std
            statistics stats
            miscellaneous misc
            introduction intro
            version ver
            attachment attach
            attention attn
            received rcvd
            approximately approx
            seconds secs
            minute minutes mins
            hour hours hrs
            week weeks wk wks linggo
            month months mos buwan
            year years yr yrs taon
            january jan enero
            february feb pebrero
            march mar marso
            april apr abril
            june jun hunyo
            july jul hulyo
            august aug agosto
            september sept sep setyembre
            october oct oktubre
            november nov nobyembre
            december dec disyembre
            monday mon lunes
            tuesday tue tues martes
            wednesday wed miyerkules
            thursday thu thurs huwebes
            friday fri biyernes
            saturday sat sabado
            department dept
            manager mgr
            management mgmt
            supervisor spvr visor
            assistant asst
            employee emp staff empleyado
            representative rep
            company kumpanya kompanya
            corporation corp
            government govt gobyerno
            office opisina
            building bldg gusali
            floor flr palapag
            room rm kwarto silid
            address addr
            appointment appt
            meeting mtg pulong
            announcement anunsyo
            project proj
            procedure process proseso
            policy rules patakaran
            guide manual instructions gabay
            report ulat
            list listahan
            record rekord talaan
            training pagsasanay
            signature pirma lagda
            approval apruba
            contract kontrata
            agreement kasunduan
            interview panayam
            applicant aplikante
            resign resignation magresign mag-resign
            benefits benepisyo
            insurance hmo
            salary sahod sweldo suweldo payroll
            overtime ot
            undertime ut
            attendance dtr
            leave vacation bakasyon
            absent liban
            late tardy huli
            holiday pista piyesta
            account acct
            accounting acctg
            transaction txn
            invoice inv
            receipt resibo
            payment bayad
            pay bayaran magbayad
            price presyo halaga
            money pera
            tax buwis
            budget badyet
            reimbursement reimburse
            buy purchase bumili bilhin
            customer client kustomer kliyente
            supplier vendor
            delivery deliver hatid
            warehouse bodega
            inventory imbentaryo
            equipment kagamitan
            visitor guest bisita
            guard gwardya guwardiya
            parking paradahan
            canteen cafeteria kantina
            restroom toilet cr banyo
            elevator lift
            vehicle car kotse sasakyan
            door pinto
            key susi
            chair upuan silya
            table mesa lamesa
            box kahon
            paper papel
            ink toner tinta
            garbage trash basura
            electricity kuryente
            brownout blackout
            water tubig
            fire sunog
            hospital ospital
            doctor doktor
            medicine gamot
            sick maysakit may-sakit
            aircon airconditioner air-conditioner
            photocopy photocopier xerox
            login log-in signin sign-in maglogin mag-login
            logout log-out signout sign-out maglogout mag-logout
            username user-name userid
            user users
            credentials creds
            authentication auth
            mfa 2fa two-factor
            verification verify
            permission permissions perms
            administrator admin
            application app
            applications apps
            computer pc desktop kompyuter
            laptop notebook
            monitor screen display
            keyboard kb
            microphone mic
            camera cam cctv
            headset headphones earphones
            projector beamer
            printer prntr
            battery batt baterya
            cable kable
            motherboard mobo
            memory ram
            harddisk hard-disk harddrive hard-drive hdd
            flashdrive flash-drive thumbdrive usb
            hardware hw
            software sw
            program prog
            system sys sistema
            server srv svr
            database db
            network ntwk
            internet net
            wifi wi-fi wireless
            connection conn koneksyon
            router rtr
            firewall fw
            bluetooth bt
            website site
            email e-mail
            telephone phone tel telepono
            cellphone cp mobile selpon
            extension ext
            screenshot ss
            powerpoint ppt pptx
            excel xls xlsx spreadsheet
            folder directory
            configuration config
            configure setup set-up
            install installation i-install iinstall
            update i-update iupdate upd8
            upgrade i-upgrade
            upload i-upload iupload
            download i-download idownload dl
            restart reboot i-restart irestart
            reset i-reset ireset
            backup back-up bkp
            synchronize sync i-sync
            troubleshoot troubleshooting tshoot
            maintenance maint
            environment env
            production prod
            development dev
            repository repo
            specifications specs
            certificate cert
            license licence lisensya
            error err
            outage downtime
            helpdesk help-desk servicedesk
            ticket tiket
            technical tech
            technician tekniko
            workstation ws
            broken sira nasira defective
            fix ayusin repair kumpunihin
            fixed naayos
            slow mabagal bagal
            fast mabilis bilis
            open buksan
            close isara
            delete remove burahin tanggalin
            change palitan baguhin
            replacement kapalit
            add idagdag magdagdag
            save i-save isave
            send ipadala i-send isend
            search find hanapin
            create gumawa
            use gamitin
            help tulong
            start simulan umpisa
            stop itigil ihinto
            finish tapusin
            new bagong
            old luma lumang
            name pangalan
            date petsa
            time oras
            lost missing nawala nawawala
            forgot nakalimutan
            wrong incorrect mali
            correct tama
            important mahalaga importante
            safe ligtas
            easy madali
            difficult mahirap
            clean linisin
            include inclusion isama
            exclude exclusion
            cancel cancellation kanselahin
            approve approved aprubahan
            submit submission ipasa
            confirm confirmation kumpirmahin
            duplicate double doble
            deduct deduction bawas
            transfer lipat ilipat
            picklist pick-list pl
            gatepass gate-pass
            """;

        private static void AddSpellingVariants(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(
            $"""
            INSERT INTO spelling_variants (words)
            SELECT string_to_array(line, ' ')
            FROM regexp_split_to_table('{SpellingVariants}', '\s*\n') WITH ORDINALITY AS lines (line, position)
            ORDER BY position;
            """);
    }
}
