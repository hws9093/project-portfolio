using System;
using System.Collections.Generic;

namespace Claw
{
    public sealed class CustomerWallet
    {
        internal CustomerWallet() { }

        public int Coins { get; internal set; }
        public int PaidIn { get; internal set; }
        public int Exchanged { get; internal set; }
    }

    public sealed class CoinEconomy
    {
        readonly GameState _state;
        readonly DayLedger _ledger;
        readonly CustomerWallet _standIn;
        readonly HashSet<CustomerWallet> _wallets = new();
        public int PocketCoins => _standIn.Coins;

        public CoinEconomy(GameState state, DayLedger ledger)
        {
            _state = state;
            _ledger = ledger;
            _standIn = new CustomerWallet();
        }

        public CustomerWallet CreateWallet()
        {
            var wallet = new CustomerWallet();
            _wallets.Add(wallet);
            return wallet;
        }

        public bool TryExchange(CustomerWallet wallet = null)
        {
            if (wallet != null && !_wallets.Contains(wallet)) return false;
            wallet ??= _standIn;
            if (_state.coins.hopper < BalanceConfig.CoinsPerBill) return false;
            _state.coins.hopper -= BalanceConfig.CoinsPerBill;
            _state.changerCash += BalanceConfig.BillWon;
            _ledger.billIncome += BalanceConfig.BillWon;
            wallet.Coins += BalanceConfig.CoinsPerBill;
            wallet.Exchanged += BalanceConfig.BillWon;
            return true;
        }

        public bool TryInsertCoin(MachineState machine, CustomerWallet wallet = null)
        {
            if (wallet != null && !_wallets.Contains(wallet)) return false;
            wallet ??= _standIn;
            if (wallet.Coins == 0) return false;
            wallet.Coins--;
            wallet.PaidIn += BalanceConfig.CoinWon;
            machine.coinBox++;
            machine.creditWon += BalanceConfig.CoinWon;
            return true;
        }

        public bool TryStartPaidRound(MachineState machine)
        {
            if (machine.broken || machine.price <= 0 || machine.creditWon < machine.price) return false;
            machine.creditWon -= machine.price;
            var entry = _ledger.ForMachine(machine.id);
            entry.plays++;
            entry.revenue += machine.price;
            return true;
        }

        public void Leave(CustomerWallet wallet = null, int machineId = -1)
        {
            wallet ??= _standIn;
            CountUnusedPocket(wallet, machineId);
            _wallets.Remove(wallet);
            if (wallet == _standIn)
            {
                wallet.PaidIn = 0;
                wallet.Exchanged = 0;
            }
        }

        void CountUnusedPocket(CustomerWallet wallet, int machineId)
        {
            int unused = wallet.Coins * BalanceConfig.CoinWon;
            _ledger.unusedPocket += unused;
            if (machineId >= 0 && unused > 0) _ledger.ForMachine(machineId).unusedPocket += unused;
            wallet.Coins = 0;
        }

        public void SettleCredits()
        {
            Leave();
            foreach (var wallet in _wallets) CountUnusedPocket(wallet, -1);
            _wallets.Clear();
            foreach (var machine in _state.machines)
            {
                _ledger.unusedMachine += machine.creditWon;
                if (machine.creditWon > 0) _ledger.ForMachine(machine.id).unusedMachine += machine.creditWon;
                machine.creditWon = 0;
            }
        }

        public int FillHopper()
        {
            int amount = Math.Min(_state.coins.sack, Math.Max(0, BalanceConfig.HopperCapacity - _state.coins.hopper));
            _state.coins.sack -= amount;
            _state.coins.hopper += amount;
            return amount;
        }

        public void CollectMachineCoins()
        {
            foreach (var machine in _state.machines)
            {
                _state.coins.sack += machine.coinBox;
                machine.coinBox = 0;
            }
        }

        public void CollectCash()
        {
            _ledger.cashCollected += _state.changerCash;
            _state.money += _state.changerCash;
            _state.changerCash = 0;
        }
    }
}
